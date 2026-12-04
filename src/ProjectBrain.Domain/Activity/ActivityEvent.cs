namespace ProjectBrain.Domain.Activity;

public enum ActivityKind
{
    Created = 0,
    Updated = 1,
    DependencyAdded = 2,
    DependencyRemoved = 3,
    Imported = 4
}

public enum ActivityEntityType
{
    Project = 0,
    Milestone = 1,
    Task = 2,
    Knowledge = 3,
    Decision = 4,
    Evidence = 5,
    TaskDependency = 6,
    OnboardingPackage = 7
}

public enum ActivityOrigin
{
    UserAction = 0,
    Import = 1
}

/// <summary>An immutable, project-owned fact recorded when a successful mutation commits.</summary>
public sealed class ActivityEvent
{
    private ActivityEvent(
        Guid id,
        Guid projectId,
        ActivityKind kind,
        ActivityEntityType entityType,
        Guid? relatedEntityId,
        ActivityOrigin origin,
        string summary,
        DateTimeOffset occurredAtUtc)
    {
        if (id == Guid.Empty) throw new ArgumentException("Activity ID is required.", nameof(id));
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Enum.IsDefined(entityType)) throw new ArgumentOutOfRangeException(nameof(entityType));
        if (!Enum.IsDefined(origin)) throw new ArgumentOutOfRangeException(nameof(origin));
        if (relatedEntityId == Guid.Empty) throw new ArgumentException("Related entity ID cannot be empty.", nameof(relatedEntityId));
        summary = (summary ?? throw new ArgumentNullException(nameof(summary))).Trim();
        if (summary.Length is < 1 or > 500)
            throw new ArgumentException("Activity summary must contain 1 to 500 characters.", nameof(summary));

        Id = id;
        ProjectId = projectId;
        Kind = kind;
        EntityType = entityType;
        RelatedEntityId = relatedEntityId;
        Origin = origin;
        Summary = summary;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }

    public Guid Id { get; }
    public Guid ProjectId { get; }
    public ActivityKind Kind { get; }
    public ActivityEntityType EntityType { get; }
    public Guid? RelatedEntityId { get; }
    public ActivityOrigin Origin { get; }
    public string Summary { get; }
    public DateTimeOffset OccurredAtUtc { get; }

    public static ActivityEvent Create(
        Guid projectId,
        ActivityKind kind,
        ActivityEntityType entityType,
        Guid? relatedEntityId,
        ActivityOrigin origin,
        string summary,
        DateTimeOffset occurredAtUtc) => new(
            Guid.NewGuid(), projectId, kind, entityType, relatedEntityId, origin, summary, occurredAtUtc);

    public static ActivityEvent Rehydrate(
        Guid id,
        Guid projectId,
        ActivityKind kind,
        ActivityEntityType entityType,
        Guid? relatedEntityId,
        ActivityOrigin origin,
        string summary,
        DateTimeOffset occurredAtUtc)
    {
        if (occurredAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Persisted activity timestamp must be UTC.", nameof(occurredAtUtc));
        return new ActivityEvent(
            id, projectId, kind, entityType, relatedEntityId, origin, summary, occurredAtUtc);
    }
}
