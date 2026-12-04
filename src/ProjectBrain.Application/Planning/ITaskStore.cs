using ProjectBrain.Domain.Planning;

namespace ProjectBrain.Application.Planning;

public interface ITaskStore
{
    Task AddAsync(ProjectTask task, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TaskSnapshot>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TaskDependency>> ListDependenciesAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<bool> AddDependencyAsync(
        Guid projectId,
        Guid taskId,
        Guid prerequisiteId,
        CancellationToken cancellationToken = default);

    Task<bool> RemoveDependencyAsync(
        Guid projectId,
        Guid taskId,
        Guid prerequisiteId,
        CancellationToken cancellationToken = default);
}
