using ProjectBrain.Domain.Planning;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Application.Planning;

/// <summary>Ranks actionable project work without network or AI calls.</summary>
public static class NextActionPlanner
{
    public static IReadOnlyList<NextAction> Plan(
        Guid projectId,
        IEnumerable<TaskSnapshot> tasks,
        IEnumerable<TaskDependency> dependencies,
        int maximum = 10)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(dependencies);
        if (maximum is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(maximum));

        return Eligible(projectId, tasks, dependencies).Take(maximum).ToArray();
    }

    internal static IEnumerable<NextAction> Eligible(Guid projectId, IEnumerable<TaskSnapshot> tasks,
        IEnumerable<TaskDependency> dependencies)
    {
        var snapshot = tasks.ToArray();
        if (snapshot.Any(task => task.ProjectId != projectId))
            throw new ArgumentException("Every task must belong to the selected project.", nameof(tasks));
        if (snapshot.Select(task => task.Id).Distinct().Count() != snapshot.Length)
            throw new ArgumentException("Duplicate task IDs are not allowed.", nameof(tasks));
        if (snapshot.Any(task => !Enum.IsDefined(task.Status) || !Enum.IsDefined(task.Priority)))
            throw new ArgumentException("Task status and priority values must be defined.", nameof(tasks));

        var links = dependencies.ToArray();
        var domainTasks = snapshot.Select(ToDomainTask).ToArray();
        var graph = new ProjectTaskGraph(
            projectId,
            domainTasks,
            links.Select(link => (link.TaskId, link.PrerequisiteId)));

        var prerequisiteCounts = links
            .GroupBy(link => link.TaskId)
            .ToDictionary(group => group.Key, group => group.Count());

        return snapshot
            .Where(task => IsActionable(task, graph))
            .Select(task => ToAction(task, prerequisiteCounts.GetValueOrDefault(task.Id)))
            .OrderBy(action => action.Kind)
            .ThenByDescending(action => action.Priority)
            .ThenBy(action => action.DueAtUtc.HasValue ? 0 : 1)
            .ThenBy(action => action.DueAtUtc)
            .ThenBy(action => action.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(action => action.TaskId);
    }

    private static bool IsActionable(TaskSnapshot task, ProjectTaskGraph graph) => task.Status switch
    {
        PlanningTaskStatus.InProgress or PlanningTaskStatus.Planned => graph.IsReady(task.Id),
        PlanningTaskStatus.Blocked => true,
        _ => false
    };

    private static NextAction ToAction(TaskSnapshot task, int prerequisiteCount)
    {
        var kind = task.Status switch
        {
            PlanningTaskStatus.InProgress => NextActionKind.ContinueTask,
            PlanningTaskStatus.Blocked => NextActionKind.ResolveBlocker,
            _ => NextActionKind.StartTask
        };
        var explanation = kind switch
        {
            NextActionKind.ContinueTask =>
                $"Continue in-progress {task.Priority.ToString().ToLowerInvariant()}-priority work; {SatisfiedText(prerequisiteCount)}.",
            NextActionKind.ResolveBlocker =>
                $"Resolve this blocker before resuming the task: {task.BlockReason}",
            _ =>
                $"Start planned {task.Priority.ToString().ToLowerInvariant()}-priority work; {SatisfiedText(prerequisiteCount)}."
        };
        return new NextAction(task.Id, task.Title, kind, task.Priority, task.DueAtUtc, explanation);
    }

    private static string SatisfiedText(int prerequisiteCount) => prerequisiteCount == 0
        ? "there are no prerequisites"
        : $"all {prerequisiteCount} prerequisite(s) are completed or verified";

    private static ProjectTask ToDomainTask(TaskSnapshot task) => ProjectTask.Rehydrate(
        task.Id,
        task.ProjectId,
        task.MilestoneId,
        task.Title,
        task.Description,
        task.Status,
        task.Priority,
        task.BlockReason,
        task.DueAtUtc,
        task.CreatedAtUtc,
        task.UpdatedAtUtc);
}
