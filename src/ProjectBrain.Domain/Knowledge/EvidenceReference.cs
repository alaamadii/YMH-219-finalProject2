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

    private EvidenceReference(Guid id, Guid projectId, Guid? taskId, EvidenceKind kind, string label, Uri url, DateTimeOffset now)
    {
        if (id == Guid.Empty) throw new ArgumentException("Evidence ID is required.", nameof(id));
        Id = id;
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
        var parsed = ValidateUrl(url);
        return new(Guid.NewGuid(), projectId, taskId, kind, label, parsed, now ?? DateTimeOffset.UtcNow);
    }

    /// <summary>Restore a persisted evidence reference without treating it as verified proof.</summary>
    public static EvidenceReference Rehydrate(
        Guid id,
        Guid projectId,
        EvidenceKind kind,
        string label,
        string url,
        Guid? taskId,
        DateTimeOffset createdAtUtc)
    {
        if (createdAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Persisted evidence timestamp must be UTC.", nameof(createdAtUtc));
        return new EvidenceReference(id, projectId, taskId, kind, label, ValidateUrl(url), createdAtUtc);
    }

    private static Uri ValidateUrl(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (url.Length > 2048 || !Uri.TryCreate(url, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp) ||
            !string.IsNullOrEmpty(parsed.UserInfo))
            throw new ArgumentException("Evidence must use an absolute HTTP(S) URL without embedded credentials.", nameof(url));
        return parsed;
    }
}
