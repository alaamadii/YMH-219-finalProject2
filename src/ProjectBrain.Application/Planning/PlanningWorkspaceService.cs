using ProjectBrain.Application.Common;
using ProjectBrain.Domain.Planning;

namespace ProjectBrain.Application.Planning;

public sealed record MilestoneRecord(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Description,
    MilestoneStatus Status,
    DateTimeOffset? DueAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    long Revision)
{
    public (int Done, int Total, int Percent, bool Overdue) Progress(IEnumerable<TaskSnapshot> tasks, DateOnly today)
    {
        var linked = tasks.Where(t => t.ProjectId == ProjectId && t.MilestoneId == Id).ToArray();
        var done = linked.Count(t => t.Column == BoardColumn.Done);
        var overdue = DueAtUtc.HasValue && DateOnly.FromDateTime(DueAtUtc.Value.LocalDateTime) < today &&
            (linked.Length == 0 ? Status != MilestoneStatus.Completed : done < linked.Length);
        return (done, linked.Length, linked.Length == 0 ? 0 : done * 100 / linked.Length, overdue);
    }
}

public sealed class PlanningItemNotFoundException(string message) : InvalidOperationException(message);

/// <summary>UI-independent milestone, task, status, assignment, and dependency use cases.</summary>
public sealed class PlanningWorkspaceService
{
    private readonly IMilestoneStore milestoneStore;
    private readonly ITaskStore taskStore;
    private readonly ITaskAggregateStore taskAggregateStore;
    private readonly TimeProvider timeProvider;

    public PlanningWorkspaceService(
        IMilestoneStore milestoneStore,
        ITaskStore taskStore,
        ITaskAggregateStore taskAggregateStore,
        TimeProvider? timeProvider = null)
    {
        this.milestoneStore = milestoneStore ?? throw new ArgumentNullException(nameof(milestoneStore));
        this.taskStore = taskStore ?? throw new ArgumentNullException(nameof(taskStore));
        this.taskAggregateStore = taskAggregateStore ?? throw new ArgumentNullException(nameof(taskAggregateStore));
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<MilestoneRecord> CreateMilestoneAsync(
        Guid projectId,
        string title,
        string? description = null,
        DateTimeOffset? dueAtUtc = null,
        CancellationToken cancellationToken = default)
    {
        var milestone = Milestone.Create(
            projectId, title, description, dueAtUtc, timeProvider.GetUtcNow());
        await milestoneStore.AddAsync(milestone, cancellationToken);
        return ToRecord(milestone, 1);
    }

    public async Task<MilestoneRecord> GetMilestoneAsync(
        Guid projectId,
        Guid milestoneId,
        CancellationToken cancellationToken = default)
    {
        var versioned = await milestoneStore.LoadAsync(projectId, milestoneId, cancellationToken)
            ?? throw Missing("Milestone", milestoneId);
        return ToRecord(versioned.Aggregate, versioned.Revision);
    }

    public async Task<IReadOnlyList<MilestoneRecord>> ListMilestonesAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default) =>
        (await milestoneStore.ListAsync(projectId, limit, offset, cancellationToken))
            .Select(item => ToRecord(item.Aggregate, item.Revision))
            .ToArray();

    public Task<MilestoneRecord> UpdateMilestoneAsync(
        Guid projectId,
        Guid milestoneId,
        long expectedRevision,
        string title,
        string? description,
        DateTimeOffset? dueAtUtc,
        CancellationToken cancellationToken = default) => MutateMilestoneAsync(
            projectId,
            milestoneId,
            expectedRevision,
            item => item.UpdateDetails(title, description, dueAtUtc, timeProvider.GetUtcNow()),
            cancellationToken);

    public Task<MilestoneRecord> ChangeMilestoneStatusAsync(
        Guid projectId,
        Guid milestoneId,
        long expectedRevision,
        MilestoneStatus status,
        CancellationToken cancellationToken = default) => MutateMilestoneAsync(
            projectId,
            milestoneId,
            expectedRevision,
            item => item.ChangeStatus(status, timeProvider.GetUtcNow()),
            cancellationToken);

    public async Task<TaskSnapshot> CreateTaskAsync(
        Guid projectId,
        string title,
        string? description = null,
        TaskPriority priority = TaskPriority.Medium,
        DateTimeOffset? dueAtUtc = null,
        Guid? milestoneId = null,
        TaskPlan? plan = null,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var task = ProjectTask.Create(projectId, title, description, priority, now);
        task.UpdateDetails(title, description, priority, dueAtUtc, now, plan);
        if (milestoneId.HasValue)
        {
            var milestone = await milestoneStore.LoadAsync(projectId, milestoneId.Value, cancellationToken)
                ?? throw Missing("Milestone", milestoneId.Value);
            task.AssignMilestone(milestone.Aggregate, now);
        }
        await taskStore.AddAsync(task, cancellationToken);
        return ToSnapshot(task, 1);
    }

    public async Task<TaskSnapshot> GetTaskAsync(
        Guid projectId,
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        var versioned = await taskAggregateStore.LoadAsync(projectId, taskId, cancellationToken)
            ?? throw Missing("Task", taskId);
        return ToSnapshot(versioned.Aggregate, versioned.Revision);
    }

    public Task<IReadOnlyList<TaskSnapshot>> ListTasksAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default) =>
        taskStore.ListAsync(projectId, limit, offset, cancellationToken);

    public Task<TaskSnapshot> UpdateTaskAsync(
        Guid projectId,
        Guid taskId,
        long expectedRevision,
        string title,
        string? description,
        TaskPriority priority,
        DateTimeOffset? dueAtUtc,
        TaskPlan? plan = null,
        CancellationToken cancellationToken = default) => MutateTaskAsync(
            projectId,
            taskId,
            expectedRevision,
            item => item.UpdateDetails(title, description, priority, dueAtUtc, timeProvider.GetUtcNow(), plan),
            cancellationToken);

    public async Task<TaskSnapshot> AssignMilestoneAsync(
        Guid projectId,
        Guid taskId,
        long expectedRevision,
        Guid? milestoneId,
        CancellationToken cancellationToken = default)
    {
        Milestone? milestone = null;
        if (milestoneId.HasValue)
            milestone = (await milestoneStore.LoadAsync(projectId, milestoneId.Value, cancellationToken)
                ?? throw Missing("Milestone", milestoneId.Value)).Aggregate;
        return await MutateTaskAsync(
            projectId,
            taskId,
            expectedRevision,
            item => item.AssignMilestone(milestone, timeProvider.GetUtcNow()),
            cancellationToken);
    }

    public Task<TaskSnapshot> MoveTaskAsync(Guid projectId, Guid taskId, long expectedRevision,
        BoardColumn target, string? reason = null, CancellationToken cancellationToken = default) =>
        MutateTaskAsync(projectId, taskId, expectedRevision,
            item => item.Move(target, reason, timeProvider.GetUtcNow()), cancellationToken);

    public Task<TaskSnapshot> ChangeTaskStatusAsync(
        Guid projectId,
        Guid taskId,
        long expectedRevision,
        ProjectBrain.Domain.Planning.TaskStatus status,
        string? blockReason = null,
        CancellationToken cancellationToken = default) => MutateTaskAsync(
            projectId,
            taskId,
            expectedRevision,
            item => item.ChangeStatus(status, blockReason, timeProvider.GetUtcNow()),
            cancellationToken);

    public Task<TaskSnapshot> ResolveBlockerAsync(
        Guid projectId,
        Guid taskId,
        long expectedRevision,
        CancellationToken cancellationToken = default) => MutateTaskAsync(
            projectId,
            taskId,
            expectedRevision,
            item =>
            {
                if (item.Status != ProjectBrain.Domain.Planning.TaskStatus.Blocked)
                    throw new InvalidOperationException("Only a blocked task can resolve a blocker.");
                item.ChangeStatus(ProjectBrain.Domain.Planning.TaskStatus.InProgress, now: timeProvider.GetUtcNow());
            },
            cancellationToken);

    public Task<TaskSnapshot> ReopenTaskAsync(
        Guid projectId,
        Guid taskId,
        long expectedRevision,
        CancellationToken cancellationToken = default) => MutateTaskAsync(
            projectId,
            taskId,
            expectedRevision,
            item =>
            {
                if (item.Status is not (ProjectBrain.Domain.Planning.TaskStatus.Completed or
                    ProjectBrain.Domain.Planning.TaskStatus.Verified))
                    throw new InvalidOperationException("Only a completed or verified task can be reopened.");
                item.ChangeStatus(ProjectBrain.Domain.Planning.TaskStatus.InProgress, now: timeProvider.GetUtcNow());
            },
            cancellationToken);

    public Task<bool> AddDependencyAsync(
        Guid projectId,
        Guid taskId,
        Guid prerequisiteId,
        CancellationToken cancellationToken = default) =>
        taskStore.AddDependencyAsync(projectId, taskId, prerequisiteId, cancellationToken);

    public Task<bool> RemoveDependencyAsync(
        Guid projectId,
        Guid taskId,
        Guid prerequisiteId,
        CancellationToken cancellationToken = default) =>
        taskStore.RemoveDependencyAsync(projectId, taskId, prerequisiteId, cancellationToken);

    public Task<IReadOnlyList<TaskDependency>> ListDependenciesAsync(
        Guid projectId,
        CancellationToken cancellationToken = default) =>
        taskStore.ListDependenciesAsync(projectId, cancellationToken);

    private async Task<MilestoneRecord> MutateMilestoneAsync(
        Guid projectId,
        Guid milestoneId,
        long expectedRevision,
        Action<Milestone> mutation,
        CancellationToken cancellationToken)
    {
        ValidateRevision(expectedRevision);
        var versioned = await milestoneStore.LoadAsync(projectId, milestoneId, cancellationToken)
            ?? throw Missing("Milestone", milestoneId);
        if (versioned.Revision != expectedRevision)
            throw new MilestoneConcurrencyException("Milestone was modified. Reload before retrying.");
        mutation(versioned.Aggregate);
        var revision = await milestoneStore.SaveAsync(
            versioned.Aggregate, expectedRevision, cancellationToken);
        return ToRecord(versioned.Aggregate, revision);
    }

    private async Task<TaskSnapshot> MutateTaskAsync(
        Guid projectId,
        Guid taskId,
        long expectedRevision,
        Action<ProjectTask> mutation,
        CancellationToken cancellationToken)
    {
        ValidateRevision(expectedRevision);
        var versioned = await taskAggregateStore.LoadAsync(projectId, taskId, cancellationToken)
            ?? throw Missing("Task", taskId);
        if (versioned.Revision != expectedRevision)
            throw new TaskConcurrencyException("Task was modified. Reload before retrying.");
        mutation(versioned.Aggregate);
        var revision = await taskAggregateStore.SaveAsync(
            versioned.Aggregate, expectedRevision, cancellationToken);
        return ToSnapshot(versioned.Aggregate, revision);
    }

    private static void ValidateRevision(long expectedRevision) =>
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedRevision);

    private static PlanningItemNotFoundException Missing(string type, Guid id) =>
        new($"{type} '{id}' was not found in the selected project.");

    internal static MilestoneRecord ToRecord(Milestone item, long revision) => new(
        item.Id, item.ProjectId, item.Title, item.Description, item.Status, item.DueAtUtc,
        item.CreatedAtUtc, item.UpdatedAtUtc, revision);

    private static TaskSnapshot ToSnapshot(ProjectTask item, long revision) => new(
        item.Id, item.ProjectId, item.MilestoneId, item.Title, item.Description, item.Status,
        item.Priority, item.BlockReason, item.DueAtUtc, item.CreatedAtUtc, item.UpdatedAtUtc, revision)
    { Plan = item.Plan };
}
