using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Application.Knowledge;

public enum MemoryCategory { Knowledge, Decision, Problem, Solution, Rule, DevelopmentSession, FutureIdea }
public enum MemoryImportance { Low, Medium, High, Critical }

public sealed record MemoryMetadata(MemoryCategory Category = MemoryCategory.Knowledge,
    MemoryImportance Importance = MemoryImportance.Medium, bool Pinned = false,
    Guid? TaskId = null, Guid? MilestoneId = null, Guid? SolutionId = null, bool Resolved = false,
    string Tags = "")
{
    public string[] TagNames() => Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(t => new KnowledgeTag(t).Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
}

public sealed record MemoryDraft(string Title, string Content, MemoryMetadata Metadata,
    string Rationale = "", string Consequences = "", string Alternatives = "");

public sealed record ProjectMemory(Guid ProjectId, Guid Id, long Revision, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, MemoryDraft Value, DecisionStatus? DecisionStatus = null)
{
    public bool Unresolved => Value.Metadata.Category == MemoryCategory.Problem && !Value.Metadata.Resolved;
}

public sealed record MemoryFilter(string Query = "", MemoryCategory? Category = null, MemoryImportance? Importance = null,
    string Tag = "", Guid? TaskId = null, bool UnresolvedOnly = false)
{
    public bool Matches(ProjectMemory item)
    {
        var value = item.Value;
        var meta = value.Metadata;
        return (!Category.HasValue || Category == meta.Category) &&
            (!Importance.HasValue || Importance == meta.Importance) &&
            (!TaskId.HasValue || TaskId == meta.TaskId) && (!UnresolvedOnly || item.Unresolved) &&
            (string.IsNullOrWhiteSpace(Tag) || meta.TagNames().Contains(Tag.Trim(), StringComparer.OrdinalIgnoreCase)) &&
            (string.IsNullOrWhiteSpace(Query) || new[] { value.Title, value.Content, value.Rationale, value.Alternatives,
                value.Consequences, meta.Tags }.Any(s => s.Contains(Query.Trim(), StringComparison.OrdinalIgnoreCase)));
    }
}

public sealed partial class KnowledgeWorkspaceService
{
    public async Task<IReadOnlyList<ProjectMemory>> MemoriesAsync(Guid projectId, MemoryFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        var records = await knowledgeStore.ReadMemoriesAsync(projectId, cancellationToken);
        return records.Where(m => filter == null || filter.Matches(m))
            .OrderByDescending(m => m.Value.Metadata.Pinned).ThenByDescending(m => m.UpdatedAtUtc).ToArray();
    }

    public Task<Guid> SaveMemoryAsync(Guid projectId, MemoryDraft draft, ProjectMemory? original = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var meta = draft.Metadata;
        if (!Enum.IsDefined(meta.Category) || !Enum.IsDefined(meta.Importance))
            throw new ArgumentException("Invalid category or importance.");
        if (original != null && (original.ProjectId != projectId ||
            original.DecisionStatus.HasValue != (meta.Category == MemoryCategory.Decision)))
            throw new InvalidOperationException("Cannot move an entry between projects or convert a technical decision.");
        if (meta.Category != MemoryCategory.Problem && (meta.Resolved || meta.SolutionId.HasValue))
            throw new ArgumentException("Only problems can have a resolution.");
        var tags = meta.TagNames();
        if (tags.Length > 20) throw new ArgumentException("Use at most 20 tags.");
        var normalized = meta with { Tags = string.Join(", ", tags) };
        return knowledgeStore.WriteMemoryAsync(projectId, draft with { Metadata = normalized }, original,
            timeProvider.GetUtcNow(), cancellationToken);
    }
}
