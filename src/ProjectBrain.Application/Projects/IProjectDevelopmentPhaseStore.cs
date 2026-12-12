using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Projects;

/// <summary>Persistence boundary for project-owned development-phase state.</summary>
public interface IProjectDevelopmentPhaseStore
{
    Task<VersionedAggregate<ProjectDevelopmentPhaseState>?> LoadAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        ProjectDevelopmentPhaseState state,
        long expectedRevision,
        CancellationToken cancellationToken = default);
}
