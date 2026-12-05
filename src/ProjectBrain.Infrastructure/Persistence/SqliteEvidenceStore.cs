using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Project-scoped storage for immutable evidence references.</summary>
public sealed class SqliteEvidenceStore(IDbContextFactory<ProjectBrainDbContext> factory) : IEvidenceStore
{
    public async Task AddAsync(EvidenceReference evidence, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PersistenceWriteGuard.EnsureWritableProjectAsync(db, evidence.ProjectId, cancellationToken);
        if (evidence.TaskId.HasValue && !await db.Tasks.AsNoTracking().AnyAsync(
                task => task.ProjectId == evidence.ProjectId && task.Id == evidence.TaskId.Value &&
                    task.ArchivedAtUtcTicks == null,
                cancellationToken))
            throw new InvalidOperationException("Evidence task must exist in the same project.");

        db.Evidence.Add(new EvidenceRow
        {
            Id = evidence.Id,
            ProjectId = evidence.ProjectId,
            TaskId = evidence.TaskId,
            Kind = (int)evidence.Kind,
            Label = evidence.Label,
            Url = evidence.Url.OriginalString,
            CreatedAtUtc = evidence.CreatedAtUtc
        });
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            evidence.ProjectId,
            ActivityKind.Created,
            ActivityEntityType.Evidence,
            evidence.Id,
            ActivityOrigin.UserAction,
            "Evidence reference created.",
            evidence.CreatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<EvidenceReference?> GetAsync(
        Guid projectId,
        Guid evidenceId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || evidenceId == Guid.Empty)
            throw new ArgumentException("Project and evidence IDs are required.");
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Evidence.AsNoTracking().SingleOrDefaultAsync(
            evidence => evidence.ProjectId == projectId && evidence.Id == evidenceId &&
                evidence.ArchivedAtUtcTicks == null,
            cancellationToken);
        return row is null ? null : Rehydrate(row);
    }

    public async Task<IReadOnlyList<EvidenceReference>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        PersistenceWriteGuard.ValidatePage(projectId, limit, offset);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Evidence.AsNoTracking()
            .Where(evidence => evidence.ProjectId == projectId)
            .Where(evidence => evidence.ArchivedAtUtcTicks == null)
            .OrderBy(evidence => evidence.Label)
            .ThenBy(evidence => evidence.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return rows.Select(Rehydrate).ToArray();
    }

    private static EvidenceReference Rehydrate(EvidenceRow row) => EvidenceReference.Rehydrate(
        row.Id,
        row.ProjectId,
        (EvidenceKind)row.Kind,
        row.Label,
        row.Url,
        row.TaskId,
        row.CreatedAtUtc);
}
