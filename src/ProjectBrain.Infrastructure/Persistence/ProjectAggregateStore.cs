using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Common;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Validated project rehydration and optimistic-concurrency updates.</summary>
public sealed class ProjectAggregateStore(IDbContextFactory<ProjectBrainDbContext> factory) : IProjectAggregateStore
{
    public async Task<VersionedAggregate<SoftwareProject>?> LoadAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Projects.AsNoTracking().SingleOrDefaultAsync(p => p.Id == projectId, cancellationToken);
        return row is null
            ? null
            : new VersionedAggregate<SoftwareProject>(
                SoftwareProject.Rehydrate(
                    row.Id,
                    row.Name,
                    row.Description,
                    (ProjectLifecycle)row.Lifecycle,
                    row.CreatedAtUtc,
                    row.UpdatedAtUtc),
                row.Revision);
    }

    /// <summary>Atomically save against the revision observed when the aggregate was loaded.</summary>
    public async Task<long> SaveAsync(
        SoftwareProject project,
        long expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (expectedRevision <= 0 || expectedRevision == long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(expectedRevision));
        var nextRevision = expectedRevision + 1;

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var affected = await db.Projects
            .Where(p => p.Id == project.Id && p.Revision == expectedRevision)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.Name, project.Name)
                .SetProperty(p => p.Description, project.Description)
                .SetProperty(p => p.Lifecycle, (int)project.Lifecycle)
                .SetProperty(p => p.UpdatedAtUtc, project.UpdatedAtUtc)
                .SetProperty(p => p.Revision, nextRevision), cancellationToken);
        if (affected != 1)
            throw new ProjectConcurrencyException("Concurrent project update detected. Reload before retrying.");
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            project.Id,
            ActivityKind.Updated,
            ActivityEntityType.Project,
            project.Id,
            ActivityOrigin.UserAction,
            "Project updated.",
            project.UpdatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return nextRevision;
    }
}
