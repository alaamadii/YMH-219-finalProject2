namespace ProjectBrain.Domain.Planning;

/// <summary>A project-scoped delivery goal. Completion is explicitly user-confirmed.</summary>
public sealed class Milestone
{
    public Guid Id { get; }
    public Guid ProjectId { get; }
    public string Title { get; private set; }
    public string Description { get; private set; }
    public MilestoneStatus Status { get; private set; }
    public DateTimeOffset? DueAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private Milestone(Guid id, Guid projectId, string title, string description, DateTimeOffset? dueAtUtc, DateTimeOffset now)
    {
        if (id == Guid.Empty) throw new ArgumentException("Milestone ID is required.", nameof(id));
        Id = id;
        ProjectId = PlanningValidation.ProjectId(projectId);
        Title = PlanningValidation.Required(title, nameof(title), 120);
        Description = PlanningValidation.Optional(description, nameof(description), 2000);
        DueAtUtc = dueAtUtc?.ToUniversalTime();
        CreatedAtUtc = now.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
        Status = MilestoneStatus.Planned;
    }

    public static Milestone Create(Guid projectId, string title, string? description = null, DateTimeOffset? dueAtUtc = null, DateTimeOffset? now = null)
        => new(Guid.NewGuid(), projectId, title, description ?? string.Empty, dueAtUtc, now ?? DateTimeOffset.UtcNow);

    /// <summary>Restore persisted milestone state without generating a new identity.</summary>
    public static Milestone Rehydrate(
        Guid id,
        Guid projectId,
        string title,
        string? description,
        MilestoneStatus status,
        DateTimeOffset? dueAtUtc,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        PlanningValidation.EnumValue(status);
        if (createdAtUtc.Offset != TimeSpan.Zero || updatedAtUtc.Offset != TimeSpan.Zero ||
            (dueAtUtc.HasValue && dueAtUtc.Value.Offset != TimeSpan.Zero))
            throw new ArgumentException("Persisted milestone timestamps must be UTC.");
        if (updatedAtUtc < createdAtUtc)
            throw new ArgumentException("Milestone update predates creation.", nameof(updatedAtUtc));

        var milestone = new Milestone(
            id,
            projectId,
            title,
            description ?? string.Empty,
            dueAtUtc,
            createdAtUtc)
        {
            Status = status,
            UpdatedAtUtc = updatedAtUtc
        };
        return milestone;
    }

    public void UpdateDetails(string title, string? description, DateTimeOffset? dueAtUtc, DateTimeOffset? now = null)
    {
        var validTitle = PlanningValidation.Required(title, nameof(title), 120);
        var validDescription = PlanningValidation.Optional(description, nameof(description), 2000);
        var timestamp = PlanningValidation.Utc(now ?? DateTimeOffset.UtcNow, UpdatedAtUtc);
        Title = validTitle;
        Description = validDescription;
        DueAtUtc = dueAtUtc?.ToUniversalTime();
        UpdatedAtUtc = timestamp;
    }

    public void ChangeStatus(MilestoneStatus next, DateTimeOffset? now = null)
    {
        PlanningValidation.EnumValue(next);
        if (next == Status) return;
        var timestamp = PlanningValidation.Utc(now ?? DateTimeOffset.UtcNow, UpdatedAtUtc);
        Status = next;
        UpdatedAtUtc = timestamp;
    }
}
