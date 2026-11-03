namespace ProjectBrain.Domain.Knowledge;

/// <summary>
/// User-supplied evidence reference. A link or statement is not independent verification.
/// </summary>
public sealed class EvidenceReference
{
    public Guid Id { get; }
    public Guid ProjectId { get; }
    public Guid? TaskId { get; }
    public EvidenceKind Kind { get; }
    public string Label { get; }
    public Uri Url { get; }
    public DateTimeOffset CreatedAtUtc { get; }

    private EvidenceReference(Guid projectId, Guid? taskId, EvidenceKind kind, string label, Uri url, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        ProjectId = KnowledgeValidation.Project(projectId);
        if (taskId == Guid.Empty) throw new ArgumentException("Task ID must not be empty.", nameof(taskId));
        TaskId = taskId;
        Kind = KnowledgeValidation.ValidEnum(kind);
        Label = KnowledgeValidation.Required(label, nameof(label), 160);
        Url = url;
        CreatedAtUtc = now.ToUniversalTime();
    }

    public static EvidenceReference Create(Guid projectId, EvidenceKind kind, string label, string url, Guid? taskId = null, DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (url.Length > 2048 || !Uri.TryCreate(url, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp) ||
            !string.IsNullOrEmpty(parsed.UserInfo))
            throw new ArgumentException("Evidence must use an absolute HTTP(S) URL without embedded credentials.", nameof(url));
        return new(projectId, taskId, kind, label, parsed, now ?? DateTimeOffset.UtcNow);
    }
}
