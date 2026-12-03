namespace ProjectBrain.Domain.Knowledge;

/// <summary>A project-scoped note, not automatically verified against source code.</summary>
public sealed class KnowledgeEntry
{
    public Guid Id { get; }
    public Guid ProjectId { get; }
    public string Title { get; private set; }
    public string Content { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private KnowledgeEntry(Guid id, Guid projectId, string title, string content, DateTimeOffset now)
    {
        if (id == Guid.Empty) throw new ArgumentException("Knowledge entry ID is required.", nameof(id));
        Id = id;
        ProjectId = KnowledgeValidation.Project(projectId);
        Title = KnowledgeValidation.Required(title, nameof(title), 160);
        Content = KnowledgeValidation.Required(content, nameof(content), 12000);
        CreatedAtUtc = now.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
    }

    public static KnowledgeEntry Create(Guid projectId, string title, string content, DateTimeOffset? now = null)
        => new(Guid.NewGuid(), projectId, title, content, now ?? DateTimeOffset.UtcNow);

    /// <summary>Restore persisted knowledge without changing its identity or timestamps.</summary>
    public static KnowledgeEntry Rehydrate(
        Guid id,
        Guid projectId,
        string title,
        string content,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        EnsurePersistedTimestamps(createdAtUtc, updatedAtUtc);
        return new KnowledgeEntry(id, projectId, title, content, createdAtUtc)
        {
            UpdatedAtUtc = updatedAtUtc
        };
    }

    public void Update(string title, string content, DateTimeOffset? now = null)
    {
        var validTitle = KnowledgeValidation.Required(title, nameof(title), 160);
        var validContent = KnowledgeValidation.Required(content, nameof(content), 12000);
        var timestamp = KnowledgeValidation.Timestamp(now, UpdatedAtUtc);
        Title = validTitle;
        Content = validContent;
        UpdatedAtUtc = timestamp;
    }

    private static void EnsurePersistedTimestamps(DateTimeOffset createdAtUtc, DateTimeOffset updatedAtUtc)
    {
        if (createdAtUtc.Offset != TimeSpan.Zero || updatedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Persisted knowledge timestamps must be UTC.");
        if (updatedAtUtc < createdAtUtc)
            throw new ArgumentException("Knowledge update predates creation.", nameof(updatedAtUtc));
    }
}
