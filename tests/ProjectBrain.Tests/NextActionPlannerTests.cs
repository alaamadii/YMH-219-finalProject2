using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Planning;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class NextActionPlannerTests
{
    private static readonly Guid ProjectId = Guid.Parse("08ac6ae6-909f-4995-924d-9f84e352d9fb");
    private static readonly DateTimeOffset T0 = new(2026, 12, 3, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Plan_RanksContinueThenBlockerResolutionThenReadyPlannedWork()
    {
        var inProgress = ProjectTask.Create(ProjectId, "Continue feature", priority: TaskPriority.High, now: T0);
        inProgress.ChangeStatus(PlanningTaskStatus.InProgress, now: T0);
        var blocked = ProjectTask.Create(ProjectId, "Blocked release", priority: TaskPriority.Critical, now: T0);
        blocked.ChangeStatus(PlanningTaskStatus.Blocked, "Waiting for approval", T0);
        var planned = ProjectTask.Create(ProjectId, "Start tests", priority: TaskPriority.Critical, now: T0);

        var actions = NextActionPlanner.Plan(
            ProjectId,
            [Snapshot(planned), Snapshot(blocked), Snapshot(inProgress)],
            []);

        Assert.Equal(3, actions.Count);
        Assert.Equal(inProgress.Id, actions[0].TaskId);
        Assert.Equal(NextActionKind.ContinueTask, actions[0].Kind);
        Assert.Equal(blocked.Id, actions[1].TaskId);
        Assert.Equal(NextActionKind.ResolveBlocker, actions[1].Kind);
        Assert.Contains("Waiting for approval", actions[1].Explanation, StringComparison.Ordinal);
        Assert.Equal(planned.Id, actions[2].TaskId);
        Assert.Equal(NextActionKind.StartTask, actions[2].Kind);
    }

    [Fact]
    public void Plan_ExcludesFinishedAndDependencyBlockedTasksUntilPrerequisiteCompletes()
    {
        var prerequisite = ProjectTask.Create(ProjectId, "Foundation", now: T0);
        var dependent = ProjectTask.Create(ProjectId, "Dependent", priority: TaskPriority.Critical, now: T0);
        var completed = ProjectTask.Create(ProjectId, "Already done", now: T0);
        completed.ChangeStatus(PlanningTaskStatus.InProgress, now: T0);
        completed.ChangeStatus(PlanningTaskStatus.Completed, now: T0);
        var dependency = new TaskDependency(dependent.Id, prerequisite.Id);

        var before = NextActionPlanner.Plan(
            ProjectId,
            [Snapshot(prerequisite), Snapshot(dependent), Snapshot(completed)],
            [dependency]);
        Assert.Single(before);
        Assert.Equal(prerequisite.Id, before[0].TaskId);

        prerequisite.ChangeStatus(PlanningTaskStatus.InProgress, now: T0);
        prerequisite.ChangeStatus(PlanningTaskStatus.Completed, now: T0.AddMinutes(1));
        var after = NextActionPlanner.Plan(
            ProjectId,
            [Snapshot(prerequisite), Snapshot(dependent), Snapshot(completed)],
            [dependency]);
        var action = Assert.Single(after);
        Assert.Equal(dependent.Id, action.TaskId);
        Assert.Contains("all 1 prerequisite", action.Explanation, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_UsesPriorityDueDateAndStableIdentityForDeterministicTies()
    {
        var later = ProjectTask.Create(ProjectId, "Same", priority: TaskPriority.High, now: T0);
        later.UpdateDetails("Same", null, TaskPriority.High, T0.AddDays(2), T0);
        var sooner = ProjectTask.Create(ProjectId, "Same", priority: TaskPriority.High, now: T0);
        sooner.UpdateDetails("Same", null, TaskPriority.High, T0.AddDays(1), T0);
        var low = ProjectTask.Create(ProjectId, "Low", priority: TaskPriority.Low, now: T0);

        var first = NextActionPlanner.Plan(
            ProjectId,
            [Snapshot(later), Snapshot(low), Snapshot(sooner)],
            [],
            maximum: 2);
        var second = NextActionPlanner.Plan(
            ProjectId,
            [Snapshot(sooner), Snapshot(later), Snapshot(low)],
            [],
            maximum: 2);

        Assert.Equal([sooner.Id, later.Id], first.Select(action => action.TaskId));
        Assert.Equal(first, second);
    }

    [Fact]
    public void Plan_RejectsMixedProjectsUnknownDependenciesCyclesAndInvalidBounds()
    {
        var first = ProjectTask.Create(ProjectId, "First", now: T0);
        var second = ProjectTask.Create(ProjectId, "Second", now: T0);
        var foreign = ProjectTask.Create(Guid.NewGuid(), "Foreign", now: T0);

        Assert.Throws<ArgumentException>(() => NextActionPlanner.Plan(
            ProjectId, [Snapshot(first), Snapshot(foreign)], []));
        Assert.Throws<ArgumentException>(() => NextActionPlanner.Plan(
            ProjectId,
            [Snapshot(first)],
            [new TaskDependency(first.Id, Guid.NewGuid())]));
        Assert.Throws<InvalidOperationException>(() => NextActionPlanner.Plan(
            ProjectId,
            [Snapshot(first), Snapshot(second)],
            [new TaskDependency(first.Id, second.Id), new TaskDependency(second.Id, first.Id)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => NextActionPlanner.Plan(
            ProjectId, [Snapshot(first)], [], maximum: 0));
    }

    private static TaskSnapshot Snapshot(ProjectTask task) => new(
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
        task.UpdatedAtUtc,
        1);
}
