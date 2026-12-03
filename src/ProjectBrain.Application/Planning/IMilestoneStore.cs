using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Planning;

namespace ProjectBrain.Application.Planning;

/// <summary>Project-scoped persistence boundary for milestone aggregates.</summary>
public interface IMilestoneStore
{
    Task AddAsync(Milestone milestone, CancellationToken cancellationToken = default);

    Task<VersionedAggregate<Milestone>?> LoadAsync(
        Guid projectId,
        Guid milestoneId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VersionedAggregate<Milestone>>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        Milestone milestone,
        long expectedRevision,
        CancellationToken cancellationToken = default);
}
