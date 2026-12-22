namespace ProjectBrain.Domain.Planning;

/// <summary>One project-owned work item. Dependency graph is managed by ProjectTaskGraph.</summary>
public sealed class ProjectTask
{
    public TaskPlan Plan { get; private set; } = new();
    public Guid Id { get; private set; }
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

    /// <summary>Restore persisted task state without generating a new identity.</summary>
    public static ProjectTask Rehydrate(
        Guid id, Guid projectId, Guid? milestoneId, string title, string? description,
        TaskStatus status, TaskPriority priority, string? blockReason, DateTimeOffset? dueAtUtc,
        DateTimeOffset createdAtUtc, DateTimeOffset updatedAtUtc, TaskPlan? plan = null)
    {
        if (id == Guid.Empty) throw new ArgumentException("Task ID is required.", nameof(id));
        PlanningValidation.ProjectId(projectId);
        PlanningValidation.EnumValue(status);
        PlanningValidation.EnumValue(priority);
        if (milestoneId == Guid.Empty) throw new ArgumentException("Milestone ID cannot be empty.", nameof(milestoneId));
        if (createdAtUtc.Offset != TimeSpan.Zero || updatedAtUtc.Offset != TimeSpan.Zero ||
            (dueAtUtc.HasValue && dueAtUtc.Value.Offset != TimeSpan.Zero))
            throw new ArgumentException("Persisted timestamps must be UTC.");
        if (updatedAtUtc < createdAtUtc) throw new ArgumentException("Task update predates creation.");
        var reason = PlanningValidation.Optional(blockReason, nameof(blockReason), 1000);
        if (status == TaskStatus.Blocked && reason.Length == 0)
            throw new ArgumentException("Blocked tasks require a reason.", nameof(blockReason));
        if (status != TaskStatus.Blocked && reason.Length != 0)
            throw new ArgumentException("Non-blocked tasks cannot have a block reason.", nameof(blockReason));
        var task = new ProjectTask(projectId, title, description ?? string.Empty, priority, createdAtUtc)
        {
            Plan = plan ?? new(),
            Id = id,
            MilestoneId = milestoneId,
            Status = status,
            BlockReason = status == TaskStatus.Blocked ? reason : null,
            DueAtUtc = dueAtUtc,
            UpdatedAtUtc = updatedAtUtc
        };
        return task;
    }

    public static ProjectTask Create(Guid projectId, string title, string? description = null, TaskPriority priority = TaskPriority.Medium, DateTimeOffset? now = null)
        => new(projectId, title, description ?? string.Empty, priority, now ?? DateTimeOffset.UtcNow);

    public void UpdateDetails(string title, string? description, TaskPriority priority, DateTimeOffset? dueAtUtc, DateTimeOffset? now = null, TaskPlan? plan = null)
    {
        var validTitle = PlanningValidation.Required(title, nameof(title), 160);
        var validDescription = PlanningValidation.Optional(description, nameof(description), 4000);
        PlanningValidation.EnumValue(priority);
        var timestamp = PlanningValidation.Utc(now ?? DateTimeOffset.UtcNow, UpdatedAtUtc);
        var updated = plan ?? Plan;
        updated.Validate(dueAtUtc);
        if (updated.Backlog && Status != TaskStatus.Planned)
            throw new InvalidOperationException("Only planned tasks can be in Backlog.");
        Plan = updated;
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
        if (next == Status)
        {
            if (next != TaskStatus.Blocked || reason == BlockReason) return;
            var blockedUpdateTimestamp = PlanningValidation.Utc(now ?? DateTimeOffset.UtcNow, UpdatedAtUtc);
            BlockReason = reason;
            UpdatedAtUtc = blockedUpdateTimestamp;
            return;
        }
        if (!IsAllowedTransition(Status, next))
            throw new InvalidOperationException($"Task status cannot change from {Status} to {next}.");
        var timestamp = PlanningValidation.Utc(now ?? DateTimeOffset.UtcNow, UpdatedAtUtc);
        Plan = Plan with { Backlog = false };
        Status = next;
        BlockReason = next == TaskStatus.Blocked ? reason : null;
        UpdatedAtUtc = timestamp;
    }

    public void Move(BoardColumn target, string? reason, DateTimeOffset now)
    {
        if (Plan.Column(Status) == target) return;
        if (target is BoardColumn.Backlog or BoardColumn.ToDo)
        {
            if (Status != TaskStatus.Planned) throw new InvalidOperationException("Only planned tasks can move between Backlog and To Do.");
            UpdatedAtUtc = PlanningValidation.Utc(now, UpdatedAtUtc);
            Plan = Plan with { Backlog = target == BoardColumn.Backlog };
            return;
        }
        ChangeStatus(target switch
        {
            BoardColumn.InProgress => TaskStatus.InProgress,
            BoardColumn.Blocked => TaskStatus.Blocked,
            BoardColumn.Done => TaskStatus.Completed,
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        }, reason, now);
    }

    private static bool IsAllowedTransition(TaskStatus current, TaskStatus next) => (current, next) switch
    {
        (TaskStatus.Planned, TaskStatus.InProgress or TaskStatus.Blocked) => true,
        (TaskStatus.InProgress, TaskStatus.Blocked or TaskStatus.Completed) => true,
        (TaskStatus.Blocked, TaskStatus.InProgress) => true,
        (TaskStatus.Completed, TaskStatus.Verified or TaskStatus.InProgress) => true,
        (TaskStatus.Verified, TaskStatus.InProgress) => true,
        _ => false
    };
}
