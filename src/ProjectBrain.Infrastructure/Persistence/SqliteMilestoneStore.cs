using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Common;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Validated, project-scoped milestone persistence.</summary>
public sealed class SqliteMilestoneStore(IDbContextFactory<ProjectBrainDbContext> factory) : IMilestoneStore
{
    public async Task AddAsync(Milestone milestone, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(milestone);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PersistenceWriteGuard.EnsureWritableProjectAsync(db, milestone.ProjectId, cancellationToken);
        db.Milestones.Add(new MilestoneRow
        {
            Id = milestone.Id,
            ProjectId = milestone.ProjectId,
            Title = milestone.Title,
            Description = milestone.Description,
            Status = (int)milestone.Status,
            DueAtUtc = milestone.DueAtUtc,
            CreatedAtUtc = milestone.CreatedAtUtc,
            UpdatedAtUtc = milestone.UpdatedAtUtc
        });
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            milestone.ProjectId,
            ActivityKind.Created,
            ActivityEntityType.Milestone,
            milestone.Id,
            ActivityOrigin.UserAction,
            "Milestone created.",
            milestone.CreatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<VersionedAggregate<Milestone>?> LoadAsync(
        Guid projectId,
        Guid milestoneId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || milestoneId == Guid.Empty)
            throw new ArgumentException("Project and milestone IDs are required.");
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Milestones.AsNoTracking().SingleOrDefaultAsync(
            milestone => milestone.ProjectId == projectId && milestone.Id == milestoneId &&
                milestone.ArchivedAtUtcTicks == null,
            cancellationToken);
        return row is null ? null : Rehydrate(row);
    }

    public async Task<IReadOnlyList<VersionedAggregate<Milestone>>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        PersistenceWriteGuard.ValidatePage(projectId, limit, offset);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Milestones.AsNoTracking()
            .Where(milestone => milestone.ProjectId == projectId)
            .Where(milestone => milestone.ArchivedAtUtcTicks == null)
            .OrderBy(milestone => milestone.Title)
            .ThenBy(milestone => milestone.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return rows.Select(Rehydrate).ToArray();
    }

    public async Task<long> SaveAsync(
        Milestone milestone,
        long expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(milestone);
        var nextRevision = PersistenceWriteGuard.NextRevision(expectedRevision);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var affected = await db.Milestones
            .Where(row => row.Id == milestone.Id && row.ProjectId == milestone.ProjectId &&
                row.ArchivedAtUtcTicks == null &&
                row.Revision == expectedRevision &&
                db.Projects.Any(project => project.Id == milestone.ProjectId &&
                    project.Lifecycle != (int)ProjectLifecycle.Archived))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Title, milestone.Title)
                .SetProperty(row => row.Description, milestone.Description)
                .SetProperty(row => row.Status, (int)milestone.Status)
                .SetProperty(row => row.DueAtUtc, milestone.DueAtUtc)
                .SetProperty(row => row.UpdatedAtUtc, milestone.UpdatedAtUtc)
                .SetProperty(row => row.Revision, nextRevision), cancellationToken);
        if (affected != 1)
        {
            await PersistenceWriteGuard.EnsureWritableProjectAsync(db, milestone.ProjectId, cancellationToken);
            throw new MilestoneConcurrencyException("Milestone was modified or removed. Reload before retrying.");
        }
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            milestone.ProjectId,
            ActivityKind.Updated,
            ActivityEntityType.Milestone,
            milestone.Id,
            ActivityOrigin.UserAction,
            $"Milestone updated: {milestone.Status}, deadline {milestone.DueAtUtc?.ToLocalTime().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "unset"}.",
            milestone.UpdatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return nextRevision;
    }

    private static VersionedAggregate<Milestone> Rehydrate(MilestoneRow row) => new(
        Milestone.Rehydrate(
            row.Id,
            row.ProjectId,
            row.Title,
            row.Description,
            (MilestoneStatus)row.Status,
            row.DueAtUtc,
            row.CreatedAtUtc,
            row.UpdatedAtUtc),
        row.Revision);
}
