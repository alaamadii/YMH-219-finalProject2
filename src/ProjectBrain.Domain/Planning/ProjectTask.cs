namespace ProjectBrain.Domain.Planning;

/// <summary>One project-owned work item. Dependency graph is managed by ProjectTaskGraph.</summary>
public sealed class ProjectTask
{
    public Guid Id { get; }
    public Guid ProjectId { get; }
    public Guid? MilestoneId { get; private set; }
    public string Title { get; private set; }
    public string Description { get; private set; }
    public TaskStatus Status { get; private set; }
    public TaskPriority Priority { get; private set; }
    public DateTimeOffset? DueAtUtc { get; private set; }
    public string? BlockReason { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private ProjectTask(Guid projectId, string title, string description, TaskPriority priority, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        ProjectId = PlanningValidation.ProjectId(projectId);
        Title = PlanningValidation.Required(title, nameof(title), 160);
        Description = PlanningValidation.Optional(description, nameof(description), 4000);
        Priority = PlanningValidation.EnumValue(priority);
        CreatedAtUtc = now.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
        Status = TaskStatus.Planned;
    }

    public static ProjectTask Create(Guid projectId, string title, string? description = null, TaskPriority priority = TaskPriority.Medium, DateTimeOffset? now = null)
        => new(projectId, title, description ?? string.Empty, priority, now ?? DateTimeOffset.UtcNow);

    public void UpdateDetails(string title, string? description, TaskPriority priority, DateTimeOffset? dueAtUtc, DateTimeOffset? now = null)
    {
        var validTitle = PlanningValidation.Required(title, nameof(title), 160);
        var validDescription = PlanningValidation.Optional(description, nameof(description), 4000);
        PlanningValidation.EnumValue(priority);
        var timestamp = PlanningValidation.Utc(now ?? DateTimeOffset.UtcNow, UpdatedAtUtc);
        Title = validTitle;
        Description = validDescription;
        Priority = priority;
        DueAtUtc = dueAtUtc?.ToUniversalTime();
        UpdatedAtUtc = timestamp;
    }

    public void AssignMilestone(Milestone? milestone, DateTimeOffset? now = null)
    {
        if (milestone is not null && milestone.ProjectId != ProjectId)
            throw new InvalidOperationException("A task cannot belong to a milestone in another project.");
        var timestamp = PlanningValidation.Utc(now ?? DateTimeOffset.UtcNow, UpdatedAtUtc);
        MilestoneId = milestone?.Id;
        UpdatedAtUtc = timestamp;
    }

    public void ChangeStatus(TaskStatus next, string? blockReason = null, DateTimeOffset? now = null)
    {
        PlanningValidation.EnumValue(next);
        var reason = PlanningValidation.Optional(blockReason, nameof(blockReason), 1000);
        if (next == TaskStatus.Blocked && reason.Length == 0)
            throw new ArgumentException("A blocked task requires a reason.", nameof(blockReason));
        if (next == TaskStatus.Verified && Status != TaskStatus.Completed)
            throw new InvalidOperationException("Only a completed task can be verified.");
        if (next == Status && (next != TaskStatus.Blocked || reason == BlockReason)) return;
        var timestamp = PlanningValidation.Utc(now ?? DateTimeOffset.UtcNow, UpdatedAtUtc);
        Status = next;
        BlockReason = next == TaskStatus.Blocked ? reason : null;
        UpdatedAtUtc = timestamp;
    }
}
