using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Application.Knowledge;

/// <summary>Project-scoped persistence boundary for knowledge entries.</summary>
public interface IKnowledgeEntryStore
{
    Task<IReadOnlyList<ProjectMemory>> ReadMemoriesAsync(Guid projectId, CancellationToken cancellationToken);
    Task<Guid> WriteMemoryAsync(Guid projectId, MemoryDraft draft, ProjectMemory? original,
        DateTimeOffset now, CancellationToken cancellationToken);

    Task AddAsync(KnowledgeEntry entry, CancellationToken cancellationToken = default);

    Task<VersionedAggregate<KnowledgeEntry>?> LoadAsync(
        Guid projectId,
        Guid entryId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VersionedAggregate<KnowledgeEntry>>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VersionedAggregate<KnowledgeEntry>>> SearchAsync(
        Guid projectId,
        string? query,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VersionedAggregate<KnowledgeEntry>>> RecentAsync(
        Guid projectId, int limit, CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        KnowledgeEntry entry,
        long expectedRevision,
        CancellationToken cancellationToken = default);
}
