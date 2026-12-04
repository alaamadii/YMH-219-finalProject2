using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Application.Knowledge;

/// <summary>Project-scoped persistence boundary for technical decisions.</summary>
public interface ITechnicalDecisionStore
{
    Task AddAsync(TechnicalDecision decision, CancellationToken cancellationToken = default);

    Task<VersionedAggregate<TechnicalDecision>?> LoadAsync(
        Guid projectId,
        Guid decisionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VersionedAggregate<TechnicalDecision>>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VersionedAggregate<TechnicalDecision>>> SearchAsync(
        Guid projectId,
        string? query,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        TechnicalDecision decision,
        long expectedRevision,
        CancellationToken cancellationToken = default);
}
