using ProjectBrain.Application.Activity;
using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Application.Dashboard;

public sealed record MilestoneStatusSummary(int Total, int Planned, int InProgress, int Completed);

public sealed record ProjectDashboard(
    ProjectRecord Project,
    ProjectProgress? Progress,
    MilestoneStatusSummary Milestones,
    IReadOnlyList<TaskSnapshot> Blockers,
    IReadOnlyList<NextAction> NextActions,
    IReadOnlyList<ActivityEvent> RecentActivity,
    DateTimeOffset LastUpdatedAtUtc,
    bool PlanningDataComplete,
    string? MissingDataReason,
    ProjectDevelopmentPhase DevelopmentPhase);

/// <summary>Offline dashboard composition from project-scoped persisted facts.</summary>
public sealed class ProjectDashboardService
{
    private const int MaximumPlanningRows = 200;
    private readonly IProjectRepository projectRepository;
    private readonly IMilestoneStore milestoneStore;
    private readonly ITaskStore taskStore;
    private readonly IActivityEventStore activityStore;
    private readonly IProjectDevelopmentPhaseStore phaseStore;

    public ProjectDashboardService(
        IProjectRepository projectRepository,
        IMilestoneStore milestoneStore,
        ITaskStore taskStore,
        IActivityEventStore activityStore,
        IProjectDevelopmentPhaseStore phaseStore)
    {
        this.projectRepository = projectRepository ?? throw new ArgumentNullException(nameof(projectRepository));
        this.milestoneStore = milestoneStore ?? throw new ArgumentNullException(nameof(milestoneStore));
        this.taskStore = taskStore ?? throw new ArgumentNullException(nameof(taskStore));
        this.activityStore = activityStore ?? throw new ArgumentNullException(nameof(activityStore));
        this.phaseStore = phaseStore ?? throw new ArgumentNullException(nameof(phaseStore));
    }

    public async Task<ProjectDashboard> GetAsync(
        Guid projectId,
        int recentActivityLimit = 20,
        int nextActionLimit = 5,
        CancellationToken cancellationToken = default) =>
        (await ReadAsync(projectId, recentActivityLimit, nextActionLimit, false, cancellationToken)).Dashboard;

    internal async Task<(ProjectDashboard Dashboard, IReadOnlyList<TaskSnapshot> Tasks,
        IReadOnlyList<MilestoneRecord> Milestones, IReadOnlyList<TaskDependency> Dependencies, IReadOnlyList<NextAction> Eligible)> ReadAsync(
        Guid projectId, int recentActivityLimit, int nextActionLimit, bool allRows, CancellationToken cancellationToken)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        if (recentActivityLimit is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(recentActivityLimit));
        if (nextActionLimit is < 1 or > 20)
            throw new ArgumentOutOfRangeException(nameof(nextActionLimit));

        var projectTask = projectRepository.GetAsync(projectId, cancellationToken);
        var milestonesTask = milestoneStore.ListAsync(
            projectId, MaximumPlanningRows, cancellationToken: cancellationToken);
        var tasksTask = taskStore.ListAsync(
            projectId, MaximumPlanningRows, cancellationToken: cancellationToken);
        var dependenciesTask = taskStore.ListDependenciesAsync(projectId, cancellationToken);
        var activityTask = activityStore.ListAsync(
            projectId, limit: recentActivityLimit, cancellationToken: cancellationToken);
        var phaseTask = phaseStore.LoadAsync(projectId, cancellationToken);
        await Task.WhenAll(projectTask, milestonesTask, tasksTask, dependenciesTask, activityTask, phaseTask);

        var project = await projectTask ?? throw new ProjectNotFoundException(projectId);
        var milestones = await milestonesTask;
        var tasks = await tasksTask;
        if (allRows)
        {
            tasks = await ReadRemainingAsync(tasks, offset =>
                taskStore.ListAsync(projectId, MaximumPlanningRows, offset, cancellationToken));
            milestones = await ReadRemainingAsync(milestones, offset =>
                milestoneStore.ListAsync(projectId, MaximumPlanningRows, offset, cancellationToken));
        }
        var dependencies = await dependenciesTask;
        var activity = await activityTask;
        var phase = await phaseTask ?? throw new InvalidDataException(
            "Project development phase is missing from persisted project state.");
        var complete = allRows || tasks.Count < MaximumPlanningRows && milestones.Count < MaximumPlanningRows;

        var progress = complete ? CalculateProgress(tasks) : null;
        var blockers = tasks
            .Where(item => item.Status == PlanningTaskStatus.Blocked)
            .OrderByDescending(item => item.Priority)
            .ThenBy(item => item.DueAtUtc.HasValue ? 0 : 1)
            .ThenBy(item => item.DueAtUtc)
            .ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .ToArray();
        var eligible = complete ? NextActionPlanner.Eligible(projectId, tasks, dependencies).ToArray() : [];
        var nextActions = eligible.Take(nextActionLimit).ToArray();
        var milestoneSummary = new MilestoneStatusSummary(
            milestones.Count,
            milestones.Count(item => item.Aggregate.Status == MilestoneStatus.Planned),
            milestones.Count(item => item.Aggregate.Status == MilestoneStatus.InProgress),
            milestones.Count(item => item.Aggregate.Status == MilestoneStatus.Completed));
        var lastUpdated = new[]
        {
            project.UpdatedAtUtc,
            tasks.Count == 0 ? project.UpdatedAtUtc : tasks.Max(item => item.UpdatedAtUtc),
            milestones.Count == 0 ? project.UpdatedAtUtc : milestones.Max(item => item.Aggregate.UpdatedAtUtc),
            activity.Count == 0 ? project.UpdatedAtUtc : activity.Max(item => item.OccurredAtUtc),
            phase.Aggregate.UpdatedAtUtc
        }.Max();

        var dashboard = new ProjectDashboard(
            project,
            progress,
            milestoneSummary,
            blockers,
            nextActions,
            activity,
            lastUpdated,
            complete,
            complete ? null : "Planning data exceeds the 200-row dashboard safety bound; open the detailed views for complete results.",
            phase.Aggregate.Phase);
        return (dashboard, tasks, allRows ? milestones.Select(m =>
            PlanningWorkspaceService.ToRecord(m.Aggregate, m.Revision)).ToArray() : [], dependencies, eligible);
    }

    private static async Task<IReadOnlyList<T>> ReadRemainingAsync<T>(IReadOnlyList<T> first,
        Func<int, Task<IReadOnlyList<T>>> read)
    {
        if (first.Count < MaximumPlanningRows) return first;
        var rows = first.ToList();
        while (true)
        {
            var page = await read(rows.Count);
            rows.AddRange(page);
            if (page.Count < MaximumPlanningRows) return rows;
        }
    }

    private static ProjectProgress CalculateProgress(IReadOnlyList<TaskSnapshot> tasks) => new(
        tasks.Count,
        tasks.Count(item => item.Status == PlanningTaskStatus.Planned),
        tasks.Count(item => item.Status == PlanningTaskStatus.InProgress),
        tasks.Count(item => item.Status == PlanningTaskStatus.Blocked),
        tasks.Count(item => item.Status == PlanningTaskStatus.Completed),
        tasks.Count(item => item.Status == PlanningTaskStatus.Verified));
}
