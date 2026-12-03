using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Projects;

/// <summary>Persistence boundary for identity-preserving project updates.</summary>
public interface IProjectAggregateStore
{
    Task<VersionedAggregate<SoftwareProject>?> LoadAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        SoftwareProject project,
        long expectedRevision,
        CancellationToken cancellationToken = default);
}
