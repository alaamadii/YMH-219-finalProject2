using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Common;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Validated, project-scoped technical-decision persistence.</summary>
public sealed class SqliteTechnicalDecisionStore(IDbContextFactory<ProjectBrainDbContext> factory) : ITechnicalDecisionStore
{
    public async Task AddAsync(TechnicalDecision decision, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decision);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PersistenceWriteGuard.EnsureWritableProjectAsync(db, decision.ProjectId, cancellationToken);
        db.Decisions.Add(new DecisionRow
        {
            Id = decision.Id,
            ProjectId = decision.ProjectId,
            Title = decision.Title,
            Context = decision.Context,
            Rationale = decision.Rationale,
            Alternatives = decision.Alternatives,
            Consequences = decision.Consequences,
            Status = (int)decision.Status,
            CreatedAtUtc = decision.CreatedAtUtc,
            UpdatedAtUtc = decision.UpdatedAtUtc
        });
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            decision.ProjectId,
            ActivityKind.Created,
            ActivityEntityType.Decision,
            decision.Id,
            ActivityOrigin.UserAction,
            "Technical decision created.",
            decision.CreatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<VersionedAggregate<TechnicalDecision>?> LoadAsync(
        Guid projectId,
        Guid decisionId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || decisionId == Guid.Empty)
            throw new ArgumentException("Project and decision IDs are required.");
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Decisions.AsNoTracking().SingleOrDefaultAsync(
            decision => decision.ProjectId == projectId && decision.Id == decisionId &&
                decision.ArchivedAtUtcTicks == null,
            cancellationToken);
        return row is null ? null : Rehydrate(row);
    }

    public async Task<IReadOnlyList<VersionedAggregate<TechnicalDecision>>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        PersistenceWriteGuard.ValidatePage(projectId, limit, offset);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Decisions.AsNoTracking()
            .Where(decision => decision.ProjectId == projectId)
            .Where(decision => decision.ArchivedAtUtcTicks == null)
            .OrderBy(decision => decision.Title)
            .ThenBy(decision => decision.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return rows.Select(Rehydrate).ToArray();
    }

    public async Task<IReadOnlyList<VersionedAggregate<TechnicalDecision>>> SearchAsync(
        Guid projectId,
        string? query,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        PersistenceWriteGuard.ValidatePage(projectId, limit, offset);
        var term = (query ?? string.Empty).Trim();
        if (term.Length > 120)
            throw new ArgumentException("Search text cannot exceed 120 characters.", nameof(query));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var decisions = db.Decisions.AsNoTracking().Where(
            item => item.ProjectId == projectId && item.ArchivedAtUtcTicks == null);
        if (term.Length > 0)
            decisions = decisions.Where(item =>
                EF.Functions.Like(item.Title, $"%{term}%") ||
                EF.Functions.Like(item.Context, $"%{term}%") ||
                EF.Functions.Like(item.Rationale, $"%{term}%"));
        var rows = await decisions
            .OrderBy(item => item.Title)
            .ThenBy(item => item.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return rows.Select(Rehydrate).ToArray();
    }

    public async Task<long> SaveAsync(
        TechnicalDecision decision,
        long expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decision);
        var nextRevision = PersistenceWriteGuard.NextRevision(expectedRevision);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var affected = await db.Decisions
            .Where(row => row.Id == decision.Id && row.ProjectId == decision.ProjectId &&
                row.ArchivedAtUtcTicks == null &&
                row.Revision == expectedRevision &&
                db.Projects.Any(project => project.Id == decision.ProjectId &&
                    project.Lifecycle != (int)ProjectLifecycle.Archived))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Title, decision.Title)
                .SetProperty(row => row.Context, decision.Context)
                .SetProperty(row => row.Rationale, decision.Rationale)
                .SetProperty(row => row.Alternatives, decision.Alternatives)
                .SetProperty(row => row.Consequences, decision.Consequences)
                .SetProperty(row => row.Status, (int)decision.Status)
                .SetProperty(row => row.UpdatedAtUtc, decision.UpdatedAtUtc)
                .SetProperty(row => row.Revision, nextRevision), cancellationToken);
        if (affected != 1)
        {
            await PersistenceWriteGuard.EnsureWritableProjectAsync(db, decision.ProjectId, cancellationToken);
            throw new TechnicalDecisionConcurrencyException("Decision was modified or removed. Reload before retrying.");
        }
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            decision.ProjectId,
            ActivityKind.Updated,
            ActivityEntityType.Decision,
            decision.Id,
            ActivityOrigin.UserAction,
            "Technical decision updated.",
            decision.UpdatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return nextRevision;
    }

    private static VersionedAggregate<TechnicalDecision> Rehydrate(DecisionRow row) => new(
        TechnicalDecision.Rehydrate(
            row.Id,
            row.ProjectId,
            row.Title,
            row.Context,
            row.Rationale,
            row.Alternatives,
            row.Consequences,
            (DecisionStatus)row.Status,
            row.CreatedAtUtc,
            row.UpdatedAtUtc),
        row.Revision);
}
