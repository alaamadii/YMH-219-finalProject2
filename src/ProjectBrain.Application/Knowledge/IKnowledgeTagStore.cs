using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Application.Knowledge;

public interface IKnowledgeTagStore
{
    Task<IReadOnlyList<KnowledgeTag>> ListAsync(
        Guid projectId,
        Guid entryId,
        CancellationToken cancellationToken = default);

    Task ReplaceAsync(
        Guid projectId,
        Guid entryId,
        IReadOnlyCollection<KnowledgeTag> tags,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> SearchEntryIdsAsync(
        Guid projectId,
        KnowledgeTag tag,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);
}
