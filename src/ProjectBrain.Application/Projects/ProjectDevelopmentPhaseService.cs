using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Projects;

public sealed record ProjectDevelopmentPhaseRecord(
    Guid ProjectId,
    ProjectDevelopmentPhase Phase,
    DateTimeOffset UpdatedAtUtc,
    long Revision);

/// <summary>Project-scoped development phase use cases with explicit revision checks.</summary>
public sealed class ProjectDevelopmentPhaseService
{
    private readonly IProjectDevelopmentPhaseStore store;
    private readonly TimeProvider timeProvider;

    public ProjectDevelopmentPhaseService(
        IProjectDevelopmentPhaseStore store,
        TimeProvider? timeProvider = null)
    {
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ProjectDevelopmentPhaseRecord> GetAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty)
            throw new ArgumentException("Project ID is required.", nameof(projectId));
        var versioned = await store.LoadAsync(projectId, cancellationToken)
            ?? throw new ProjectNotFoundException(projectId);
        return ToRecord(versioned.Aggregate, versioned.Revision);
    }

    public async Task<ProjectDevelopmentPhaseRecord> ChangeAsync(
        Guid projectId,
        long expectedRevision,
        ProjectDevelopmentPhase next,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty)
            throw new ArgumentException("Project ID is required.", nameof(projectId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedRevision);
        if (!Enum.IsDefined(next))
            throw new ArgumentOutOfRangeException(nameof(next));

        var versioned = await store.LoadAsync(projectId, cancellationToken)
            ?? throw new ProjectNotFoundException(projectId);
        if (versioned.Revision != expectedRevision)
            throw new ProjectConcurrencyException("Project development phase was modified. Reload before retrying.");

        if (next == versioned.Aggregate.Phase)
            return ToRecord(versioned.Aggregate, versioned.Revision);

        try
        {
            versioned.Aggregate.ChangePhase(next, timeProvider.GetUtcNow());
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidProjectDevelopmentPhaseTransitionException(
                versioned.Aggregate.Phase, next, exception);
        }

        var revision = await store.SaveAsync(versioned.Aggregate, expectedRevision, cancellationToken);
        return ToRecord(versioned.Aggregate, revision);
    }

    private static ProjectDevelopmentPhaseRecord ToRecord(
        ProjectDevelopmentPhaseState state,
        long revision) => new(state.ProjectId, state.Phase, state.UpdatedAtUtc, revision);
}
