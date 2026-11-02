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

    private KnowledgeEntry(Guid projectId, string title, string content, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        ProjectId = KnowledgeValidation.Project(projectId);
        Title = KnowledgeValidation.Required(title, nameof(title), 160);
        Content = KnowledgeValidation.Required(content, nameof(content), 12000);
        CreatedAtUtc = now.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
    }

    public static KnowledgeEntry Create(Guid projectId, string title, string content, DateTimeOffset? now = null)
        => new(projectId, title, content, now ?? DateTimeOffset.UtcNow);

    public void Update(string title, string content, DateTimeOffset? now = null)
    {
        var validTitle = KnowledgeValidation.Required(title, nameof(title), 160);
        var validContent = KnowledgeValidation.Required(content, nameof(content), 12000);
        var timestamp = KnowledgeValidation.Timestamp(now, UpdatedAtUtc);
        Title = validTitle;
        Content = validContent;
        UpdatedAtUtc = timestamp;
    }
}
