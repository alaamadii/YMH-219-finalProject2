using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Planning;

namespace ProjectBrain.Application.Planning;

public interface ITaskAggregateStore
{
    Task<VersionedAggregate<ProjectTask>?> LoadAsync(
        Guid projectId,
        Guid taskId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        ProjectTask task,
        long expectedRevision,
        CancellationToken cancellationToken = default);
}
