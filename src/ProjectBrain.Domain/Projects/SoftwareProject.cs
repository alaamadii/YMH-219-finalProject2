namespace ProjectBrain.Domain.Projects;

/// <summary>
/// A single developer-owned project boundary. No database or UI dependencies.
/// </summary>
public sealed class SoftwareProject
{
    public const int MaxNameLength = 120;
    public const int MaxDescriptionLength = 2000;

    public Guid Id { get; }
    public string Name { get; private set; }
    public string Description { get; private set; }
    public ProjectLifecycle Lifecycle { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private SoftwareProject(Guid id, string name, string description, DateTimeOffset createdAtUtc)
    {
        Id = id;
        Name = ValidateName(name);
        Description = ValidateDescription(description);
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
        Lifecycle = ProjectLifecycle.Planned;
    }

    /// <summary>Restore an existing persisted aggregate without replacing identity or timestamps.</summary>
    public static SoftwareProject Rehydrate(
        Guid id, string name, string? description, ProjectLifecycle lifecycle,
        DateTimeOffset createdAtUtc, DateTimeOffset updatedAtUtc)
    {
        if (id == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(id));
        if (!Enum.IsDefined(lifecycle)) throw new ArgumentOutOfRangeException(nameof(lifecycle));
        if (createdAtUtc.Offset != TimeSpan.Zero || updatedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Persisted project timestamps must be UTC.");
        if (updatedAtUtc < createdAtUtc)
            throw new ArgumentException("Updated timestamp cannot precede creation.");
        var project = new SoftwareProject(id, name, description ?? string.Empty, createdAtUtc);
        project.Lifecycle = lifecycle;
        project.UpdatedAtUtc = updatedAtUtc;
        return project;
    }

    public static SoftwareProject Create(string name, string? description = null, DateTimeOffset? now = null)
        => new(Guid.NewGuid(), name, description ?? string.Empty, now ?? DateTimeOffset.UtcNow);

    public void UpdateDetails(string name, string? description = null, DateTimeOffset? now = null)
    {
        EnsureEditable();
        var validName = ValidateName(name);
        var validDescription = ValidateDescription(description ?? string.Empty);
        var timestamp = ValidateTimestamp(now ?? DateTimeOffset.UtcNow);
        Name = validName;
        Description = validDescription;
        UpdatedAtUtc = timestamp;
    }

    public void ChangeLifecycle(ProjectLifecycle next, DateTimeOffset? now = null)
    {
        if (!Enum.IsDefined(next))
            throw new ArgumentOutOfRangeException(nameof(next));
        if (Lifecycle == ProjectLifecycle.Archived)
            throw new InvalidOperationException("An archived project must be restored before other changes.");
        if (next == Lifecycle) return;
        if (Lifecycle == ProjectLifecycle.Completed && next == ProjectLifecycle.Planned)
            throw new InvalidOperationException("A completed project cannot return directly to Planned.");
        var timestamp = ValidateTimestamp(now ?? DateTimeOffset.UtcNow);
        Lifecycle = next;
        UpdatedAtUtc = timestamp;
    }

    public void Restore(DateTimeOffset? now = null)
    {
        if (Lifecycle != ProjectLifecycle.Archived)
            throw new InvalidOperationException("Only archived projects can be restored.");
        var timestamp = ValidateTimestamp(now ?? DateTimeOffset.UtcNow);
        Lifecycle = ProjectLifecycle.OnHold;
        UpdatedAtUtc = timestamp;
    }

    private void EnsureEditable()
    {
        if (Lifecycle == ProjectLifecycle.Archived)
            throw new InvalidOperationException("Archived projects cannot be edited until restored.");
    }

    private DateTimeOffset ValidateTimestamp(DateTimeOffset timestamp)
    {
        var utc = timestamp.ToUniversalTime();
        if (utc < UpdatedAtUtc)
            throw new ArgumentOutOfRangeException(nameof(timestamp), "Timestamp cannot precede the previous update.");
        return utc;
    }

    private static string ValidateName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var value = name.Trim();
        if (value.Length is 0 or > MaxNameLength)
            throw new ArgumentException($"Project name must be 1–{MaxNameLength} characters.", nameof(name));
        return value;
    }

    private static string ValidateDescription(string description)
    {
        var value = description.Trim();
        if (value.Length > MaxDescriptionLength)
            throw new ArgumentException($"Description cannot exceed {MaxDescriptionLength} characters.", nameof(description));
        return value;
    }
}
