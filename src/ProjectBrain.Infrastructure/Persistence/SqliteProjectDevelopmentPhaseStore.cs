using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Common;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Validated, revision-safe persistence for a project's development phase.</summary>
public sealed class SqliteProjectDevelopmentPhaseStore(
    IDbContextFactory<ProjectBrainDbContext> factory) : IProjectDevelopmentPhaseStore
{
    public async Task<VersionedAggregate<ProjectDevelopmentPhaseState>?> LoadAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty)
            throw new ArgumentException("Project ID is required.", nameof(projectId));

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.ProjectDevelopmentPhases.AsNoTracking()
            .SingleOrDefaultAsync(item => item.ProjectId == projectId, cancellationToken);
        return row is null
            ? null
            : new VersionedAggregate<ProjectDevelopmentPhaseState>(
                ProjectDevelopmentPhaseState.Rehydrate(
                    row.ProjectId,
                    (ProjectDevelopmentPhase)row.Phase,
                    row.UpdatedAtUtc),
                row.Revision);
    }

    public async Task<long> SaveAsync(
        ProjectDevelopmentPhaseState state,
        long expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (expectedRevision <= 0 || expectedRevision == long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(expectedRevision));
        var nextRevision = expectedRevision + 1;

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var affected = await db.ProjectDevelopmentPhases
            .Where(item =>
                item.ProjectId == state.ProjectId &&
                item.Revision == expectedRevision &&
                db.Projects.Any(project =>
                    project.Id == item.ProjectId &&
                    project.Lifecycle != (int)ProjectLifecycle.Archived))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Phase, (int)state.Phase)
                .SetProperty(item => item.UpdatedAtUtc, state.UpdatedAtUtc)
                .SetProperty(item => item.Revision, nextRevision), cancellationToken);
        if (affected != 1)
        {
            var projectLifecycle = await db.Projects.AsNoTracking()
                .Where(project => project.Id == state.ProjectId)
                .Select(project => (int?)project.Lifecycle)
                .SingleOrDefaultAsync(cancellationToken);
            if (projectLifecycle == (int)ProjectLifecycle.Archived)
                throw new InvalidOperationException("Archived projects cannot change development phase.");
            throw new ProjectConcurrencyException(
                "Concurrent project development-phase update detected. Reload before retrying.");
        }

        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            state.ProjectId,
            ActivityKind.Updated,
            ActivityEntityType.Project,
            state.ProjectId,
            ActivityOrigin.UserAction,
            $"Project development phase changed to {state.Phase}.",
            state.UpdatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return nextRevision;
    }
}
