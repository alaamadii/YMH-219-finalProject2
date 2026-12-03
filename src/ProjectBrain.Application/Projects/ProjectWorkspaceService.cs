using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Projects;

/// <summary>
/// UI-independent project workspace use cases. Persistence conflicts are explicit and
/// no operation silently retries or overwrites another revision.
/// </summary>
public sealed class ProjectWorkspaceService
{
    private readonly IProjectRepository repository;
    private readonly IProjectAggregateStore aggregateStore;
    private readonly TimeProvider timeProvider;

    public ProjectWorkspaceService(
        IProjectRepository repository,
        IProjectAggregateStore aggregateStore,
        TimeProvider? timeProvider = null)
    {
        this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
        this.aggregateStore = aggregateStore ?? throw new ArgumentNullException(nameof(aggregateStore));
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ProjectRecord> CreateAsync(
        string name,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        var project = SoftwareProject.Create(name, description, timeProvider.GetUtcNow());
        await repository.AddAsync(project, cancellationToken);
        return await repository.GetAsync(project.Id, cancellationToken)
            ?? throw new InvalidOperationException("Created project could not be reloaded.");
    }

    public async Task<ProjectRecord> GetAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
        => await repository.GetAsync(projectId, cancellationToken)
            ?? throw new ProjectNotFoundException(projectId);

    public Task<IReadOnlyList<ProjectRecord>> SearchAsync(
        string? query,
        bool includeArchived = false,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
        => repository.SearchAsync(query, includeArchived, limit, offset, cancellationToken);

    public Task<ProjectRecord> UpdateDetailsAsync(
        Guid projectId,
        long expectedRevision,
        string name,
        string? description = null,
        CancellationToken cancellationToken = default)
        => MutateAsync(
            projectId,
            expectedRevision,
            project => project.UpdateDetails(name, description, timeProvider.GetUtcNow()),
            cancellationToken);

    public Task<ProjectRecord> ChangeLifecycleAsync(
        Guid projectId,
        long expectedRevision,
        ProjectLifecycle lifecycle,
        CancellationToken cancellationToken = default)
        => MutateAsync(
            projectId,
            expectedRevision,
            project => project.ChangeLifecycle(lifecycle, timeProvider.GetUtcNow()),
            cancellationToken);

    public Task<ProjectRecord> ArchiveAsync(
        Guid projectId,
        long expectedRevision,
        CancellationToken cancellationToken = default)
        => ChangeLifecycleAsync(
            projectId,
            expectedRevision,
            ProjectLifecycle.Archived,
            cancellationToken);

    public Task<ProjectRecord> RestoreAsync(
        Guid projectId,
        long expectedRevision,
        CancellationToken cancellationToken = default)
        => MutateAsync(
            projectId,
            expectedRevision,
            project => project.Restore(timeProvider.GetUtcNow()),
            cancellationToken);

    private async Task<ProjectRecord> MutateAsync(
        Guid projectId,
        long expectedRevision,
        Action<SoftwareProject> mutation,
        CancellationToken cancellationToken)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedRevision);

        var versioned = await aggregateStore.LoadAsync(projectId, cancellationToken)
            ?? throw new ProjectNotFoundException(projectId);
        if (versioned.Revision != expectedRevision)
            throw new ProjectConcurrencyException("Project was modified. Reload before retrying.");

        mutation(versioned.Aggregate);
        var nextRevision = await aggregateStore.SaveAsync(
            versioned.Aggregate,
            expectedRevision,
            cancellationToken);
        return ToRecord(versioned.Aggregate, nextRevision);
    }

    private static ProjectRecord ToRecord(SoftwareProject project, long revision) => new(
        project.Id,
        project.Name,
        project.Description,
        project.Lifecycle,
        project.CreatedAtUtc,
        project.UpdatedAtUtc,
        revision);
}
