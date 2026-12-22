using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Application.Knowledge;

public sealed record KnowledgeEntryRecord(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Content,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    long Revision);

public sealed record TechnicalDecisionRecord(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Context,
    string Rationale,
    string Alternatives,
    string Consequences,
    DecisionStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    long Revision);

public sealed class KnowledgeItemNotFoundException(string message) : InvalidOperationException(message);

/// <summary>UI-independent knowledge, decision, and user-entered evidence workflows.</summary>
public sealed partial class KnowledgeWorkspaceService
{
    private readonly IKnowledgeEntryStore knowledgeStore;
    private readonly ITechnicalDecisionStore decisionStore;
    private readonly IEvidenceStore evidenceStore;
    private readonly IKnowledgeTagStore tagStore;
    private readonly TimeProvider timeProvider;

    public KnowledgeWorkspaceService(
        IKnowledgeEntryStore knowledgeStore,
        ITechnicalDecisionStore decisionStore,
        IEvidenceStore evidenceStore,
        IKnowledgeTagStore tagStore,
        TimeProvider? timeProvider = null)
    {
        this.knowledgeStore = knowledgeStore ?? throw new ArgumentNullException(nameof(knowledgeStore));
        this.decisionStore = decisionStore ?? throw new ArgumentNullException(nameof(decisionStore));
        this.evidenceStore = evidenceStore ?? throw new ArgumentNullException(nameof(evidenceStore));
        this.tagStore = tagStore ?? throw new ArgumentNullException(nameof(tagStore));
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<KnowledgeEntryRecord> CreateKnowledgeAsync(
        Guid projectId,
        string title,
        string content,
        CancellationToken cancellationToken = default)
    {
        var item = KnowledgeEntry.Create(projectId, title, content, timeProvider.GetUtcNow());
        await knowledgeStore.AddAsync(item, cancellationToken);
        return ToRecord(item, 1);
    }

    public async Task<KnowledgeEntryRecord> GetKnowledgeAsync(
        Guid projectId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        var item = await knowledgeStore.LoadAsync(projectId, entryId, cancellationToken)
            ?? throw Missing("Knowledge entry", entryId);
        return ToRecord(item.Aggregate, item.Revision);
    }

    public async Task<IReadOnlyList<KnowledgeEntryRecord>> SearchKnowledgeAsync(
        Guid projectId,
        string? query,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default) =>
        (await knowledgeStore.SearchAsync(projectId, query, limit, offset, cancellationToken))
            .Select(item => ToRecord(item.Aggregate, item.Revision))
            .ToArray();

    public async Task<IReadOnlyList<KnowledgeEntryRecord>> RecentAsync(
        Guid projectId, int limit, CancellationToken cancellationToken = default) =>
        (await knowledgeStore.RecentAsync(projectId, limit, cancellationToken))
            .Select(item => ToRecord(item.Aggregate, item.Revision)).ToArray();

    public async Task<KnowledgeEntryRecord> UpdateKnowledgeAsync(
        Guid projectId,
        Guid entryId,
        long expectedRevision,
        string title,
        string content,
        CancellationToken cancellationToken = default)
    {
        ValidateRevision(expectedRevision);
        var item = await knowledgeStore.LoadAsync(projectId, entryId, cancellationToken)
            ?? throw Missing("Knowledge entry", entryId);
        if (item.Revision != expectedRevision)
            throw new KnowledgeEntryConcurrencyException("Knowledge entry was modified. Reload before retrying.");
        item.Aggregate.Update(title, content, timeProvider.GetUtcNow());
        var revision = await knowledgeStore.SaveAsync(item.Aggregate, expectedRevision, cancellationToken);
        return ToRecord(item.Aggregate, revision);
    }

    public async Task<IReadOnlyList<KnowledgeTag>> GetKnowledgeTagsAsync(
        Guid projectId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        _ = await knowledgeStore.LoadAsync(projectId, entryId, cancellationToken)
            ?? throw Missing("Knowledge entry", entryId);
        return await tagStore.ListAsync(projectId, entryId, cancellationToken);
    }

    public async Task<IReadOnlyList<KnowledgeTag>> ReplaceKnowledgeTagsAsync(
        Guid projectId,
        Guid entryId,
        IEnumerable<string> tags,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tags);
        var normalized = tags.Select(value => new KnowledgeTag(value)).ToArray();
        if (normalized.Length > 20)
            throw new ArgumentException("A knowledge entry can have at most 20 tags.", nameof(tags));
        if (normalized.Select(item => item.Name).Distinct(StringComparer.Ordinal).Count() != normalized.Length)
            throw new ArgumentException("Duplicate tags are not allowed.", nameof(tags));
        _ = await knowledgeStore.LoadAsync(projectId, entryId, cancellationToken)
            ?? throw Missing("Knowledge entry", entryId);
        await tagStore.ReplaceAsync(
            projectId, entryId, normalized, timeProvider.GetUtcNow(), cancellationToken);
        return normalized;
    }

    public async Task<IReadOnlyList<KnowledgeEntryRecord>> SearchKnowledgeByTagAsync(
        Guid projectId,
        string tag,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var ids = await tagStore.SearchEntryIdsAsync(
            projectId, new KnowledgeTag(tag), limit, offset, cancellationToken);
        var loads = ids.Select(id => knowledgeStore.LoadAsync(projectId, id, cancellationToken)).ToArray();
        var entries = await Task.WhenAll(loads);
        return entries
            .Where(item => item is not null)
            .Select(item => ToRecord(item!.Aggregate, item.Revision))
            .ToArray();
    }

    public async Task<TechnicalDecisionRecord> CreateDecisionAsync(
        Guid projectId,
        string title,
        string context,
        string rationale,
        string? alternatives = null,
        string? consequences = null,
        CancellationToken cancellationToken = default)
    {
        var item = TechnicalDecision.Create(
            projectId, title, context, rationale, alternatives, consequences, timeProvider.GetUtcNow());
        await decisionStore.AddAsync(item, cancellationToken);
        return ToRecord(item, 1);
    }

    public async Task<TechnicalDecisionRecord> GetDecisionAsync(
        Guid projectId,
        Guid decisionId,
        CancellationToken cancellationToken = default)
    {
        var item = await decisionStore.LoadAsync(projectId, decisionId, cancellationToken)
            ?? throw Missing("Technical decision", decisionId);
        return ToRecord(item.Aggregate, item.Revision);
    }

    public async Task<IReadOnlyList<TechnicalDecisionRecord>> SearchDecisionsAsync(
        Guid projectId,
        string? query,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default) =>
        (await decisionStore.SearchAsync(projectId, query, limit, offset, cancellationToken))
            .Select(item => ToRecord(item.Aggregate, item.Revision))
            .ToArray();

    public Task<TechnicalDecisionRecord> UpdateDecisionAsync(
        Guid projectId,
        Guid decisionId,
        long expectedRevision,
        string title,
        string context,
        string rationale,
        string? alternatives,
        string? consequences,
        CancellationToken cancellationToken = default) => MutateDecisionAsync(
            projectId,
            decisionId,
            expectedRevision,
            item => item.UpdateDetails(
                title, context, rationale, alternatives, consequences, timeProvider.GetUtcNow()),
            cancellationToken);

    public Task<TechnicalDecisionRecord> ChangeDecisionStatusAsync(
        Guid projectId,
        Guid decisionId,
        long expectedRevision,
        DecisionStatus status,
        CancellationToken cancellationToken = default) => MutateDecisionAsync(
            projectId,
            decisionId,
            expectedRevision,
            item => item.ChangeStatus(status, timeProvider.GetUtcNow()),
            cancellationToken);

    public async Task<EvidenceReference> AddEvidenceAsync(
        Guid projectId,
        EvidenceKind kind,
        string label,
        string url,
        Guid? taskId = null,
        CancellationToken cancellationToken = default)
    {
        var item = EvidenceReference.Create(
            projectId, kind, label, url, taskId, timeProvider.GetUtcNow());
        await evidenceStore.AddAsync(item, cancellationToken);
        return item;
    }

    public Task<IReadOnlyList<EvidenceReference>> ListEvidenceAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default) =>
        evidenceStore.ListAsync(projectId, limit, offset, cancellationToken);

    private async Task<TechnicalDecisionRecord> MutateDecisionAsync(
        Guid projectId,
        Guid decisionId,
        long expectedRevision,
        Action<TechnicalDecision> mutation,
        CancellationToken cancellationToken)
    {
        ValidateRevision(expectedRevision);
        var item = await decisionStore.LoadAsync(projectId, decisionId, cancellationToken)
            ?? throw Missing("Technical decision", decisionId);
        if (item.Revision != expectedRevision)
            throw new TechnicalDecisionConcurrencyException("Decision was modified. Reload before retrying.");
        mutation(item.Aggregate);
        var revision = await decisionStore.SaveAsync(item.Aggregate, expectedRevision, cancellationToken);
        return ToRecord(item.Aggregate, revision);
    }

    private static void ValidateRevision(long expectedRevision) =>
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedRevision);

    private static KnowledgeItemNotFoundException Missing(string type, Guid id) =>
        new($"{type} '{id}' was not found in the selected project.");

    private static KnowledgeEntryRecord ToRecord(KnowledgeEntry item, long revision) => new(
        item.Id, item.ProjectId, item.Title, item.Content, item.CreatedAtUtc, item.UpdatedAtUtc, revision);

    private static TechnicalDecisionRecord ToRecord(TechnicalDecision item, long revision) => new(
        item.Id, item.ProjectId, item.Title, item.Context, item.Rationale, item.Alternatives,
        item.Consequences, item.Status, item.CreatedAtUtc, item.UpdatedAtUtc, revision);
}
