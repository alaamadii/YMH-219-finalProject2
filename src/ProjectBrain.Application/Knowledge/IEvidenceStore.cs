using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Application.Knowledge;

/// <summary>Persistence boundary for immutable, user-supplied evidence references.</summary>
public interface IEvidenceStore
{
    Task AddAsync(EvidenceReference evidence, CancellationToken cancellationToken = default);

    Task<EvidenceReference?> GetAsync(
        Guid projectId,
        Guid evidenceId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EvidenceReference>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);
}
