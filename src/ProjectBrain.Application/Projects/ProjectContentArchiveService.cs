namespace ProjectBrain.Application.Projects;

public enum ProjectContentType
{
    Milestone = 0,
    Task = 1,
    Knowledge = 2,
    Decision = 3,
    Evidence = 4
}

public sealed record ArchivedProjectContent(
    ProjectContentType Type,
    Guid Id,
    string Label,
    DateTimeOffset ArchivedAtUtc);

public interface IProjectContentArchiveStore
{
    Task<bool> SetArchivedAsync(
        Guid projectId,
        ProjectContentType type,
        Guid contentId,
        bool archived,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ArchivedProjectContent>> ListArchivedAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);
}

public sealed class ProjectContentArchiveService
{
    private readonly IProjectContentArchiveStore store;
    private readonly TimeProvider timeProvider;

    public ProjectContentArchiveService(
        IProjectContentArchiveStore store,
        TimeProvider? timeProvider = null)
    {
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<bool> ArchiveAsync(
        Guid projectId,
        ProjectContentType type,
        Guid contentId,
        CancellationToken cancellationToken = default) =>
        store.SetArchivedAsync(
            projectId, type, contentId, true, timeProvider.GetUtcNow(), cancellationToken);

    public Task<bool> RestoreAsync(
        Guid projectId,
        ProjectContentType type,
        Guid contentId,
        CancellationToken cancellationToken = default) =>
        store.SetArchivedAsync(
            projectId, type, contentId, false, timeProvider.GetUtcNow(), cancellationToken);

    public Task<IReadOnlyList<ArchivedProjectContent>> ListArchivedAsync(
        Guid projectId,
        CancellationToken cancellationToken = default) =>
        store.ListArchivedAsync(projectId, cancellationToken);
}
