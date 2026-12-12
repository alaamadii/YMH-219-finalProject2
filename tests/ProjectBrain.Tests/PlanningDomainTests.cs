using ProjectBrain.Domain.Planning;
using TaskStatus = ProjectBrain.Domain.Planning.TaskStatus;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class PlanningDomainTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid ProjectId = Guid.Parse("b4e7a8a8-10ac-4f1d-b6a8-93d6d7484f1d");

    public static TheoryData<TaskStatus, TaskStatus> ApprovedTaskStatusTransitions => new()
    {
        { TaskStatus.Planned, TaskStatus.InProgress },
        { TaskStatus.Planned, TaskStatus.Blocked },
        { TaskStatus.InProgress, TaskStatus.Blocked },
        { TaskStatus.InProgress, TaskStatus.Completed },
        { TaskStatus.Blocked, TaskStatus.InProgress },
        { TaskStatus.Completed, TaskStatus.Verified },
        { TaskStatus.Completed, TaskStatus.InProgress },
        { TaskStatus.Verified, TaskStatus.InProgress }
    };

    public static TheoryData<TaskStatus, TaskStatus> RejectedTaskStatusTransitions => new()
    {
        { TaskStatus.Planned, TaskStatus.Completed },
        { TaskStatus.Planned, TaskStatus.Verified },
        { TaskStatus.InProgress, TaskStatus.Planned },
        { TaskStatus.InProgress, TaskStatus.Verified },
        { TaskStatus.Blocked, TaskStatus.Planned },
        { TaskStatus.Blocked, TaskStatus.Completed },
        { TaskStatus.Blocked, TaskStatus.Verified },
        { TaskStatus.Completed, TaskStatus.Planned },
        { TaskStatus.Completed, TaskStatus.Blocked },
        { TaskStatus.Verified, TaskStatus.Planned },
        { TaskStatus.Verified, TaskStatus.Blocked },
        { TaskStatus.Verified, TaskStatus.Completed }
    };

    [Fact]
    public void Milestone_StoresProjectScopeAndNormalizedDetails()
    {
        var milestone = Milestone.Create(ProjectId, "  Release 1  ", "  First  ", now: T0);
        Assert.Equal(ProjectId, milestone.ProjectId);
        Assert.Equal("Release 1", milestone.Title);
        Assert.Equal("First", milestone.Description);
        Assert.Equal(MilestoneStatus.Planned, milestone.Status);
        Assert.Equal(T0, milestone.CreatedAtUtc);
    }

    [Fact]
    public void Milestone_InvalidEditDoesNotPartiallyChangeDetails()
    {
        var milestone = Milestone.Create(ProjectId, "Initial", now: T0);
        Assert.Throws<ArgumentException>(() => milestone.UpdateDetails("New", new string('x', 2001), null, T0.AddMinutes(1)));
        Assert.Equal("Initial", milestone.Title);
        Assert.Equal(T0, milestone.UpdatedAtUtc);
    }

    [Fact]
    public void Task_MustBelongToRealProject()
        => Assert.Throws<ArgumentException>(() => ProjectTask.Create(Guid.Empty, "Work"));

    [Fact]
    public void Task_RejectsBlankAndOverlongTitle()
    {
        Assert.Throws<ArgumentException>(() => ProjectTask.Create(ProjectId, "  "));
        Assert.Throws<ArgumentException>(() => ProjectTask.Create(ProjectId, new string('x', 161)));
    }

    [Fact]
    public void Task_RequiresBlockReasonAndCompletionBeforeVerification()
    {
        var task = ProjectTask.Create(ProjectId, "Implement", now: T0);
        Assert.Throws<ArgumentException>(() => task.ChangeStatus(TaskStatus.Blocked, now: T0.AddMinutes(1)));
        Assert.Throws<InvalidOperationException>(() => task.ChangeStatus(TaskStatus.Verified, now: T0.AddMinutes(1)));
        task.ChangeStatus(TaskStatus.Blocked, "Waiting for review", T0.AddMinutes(1));
        Assert.Equal("Waiting for review", task.BlockReason);
        task.ChangeStatus(TaskStatus.InProgress, now: T0.AddMinutes(2));
        Assert.Null(task.BlockReason);
        task.ChangeStatus(TaskStatus.Completed, now: T0.AddMinutes(3));
        task.ChangeStatus(TaskStatus.Verified, now: T0.AddMinutes(4));
        Assert.Equal(TaskStatus.Verified, task.Status);
    }

    [Theory]
    [MemberData(nameof(ApprovedTaskStatusTransitions))]
    public void Task_AllowsApprovedStatusTransition(TaskStatus current, TaskStatus next)
    {
        var task = CreateTaskInStatus(current);

        task.ChangeStatus(
            next,
            next == TaskStatus.Blocked ? "Waiting for input" : null,
            T0.AddMinutes(1));

        Assert.Equal(next, task.Status);
    }

    [Theory]
    [MemberData(nameof(RejectedTaskStatusTransitions))]
    public void Task_RejectsUnapprovedStatusTransitionWithoutMutation(TaskStatus current, TaskStatus next)
    {
        var task = CreateTaskInStatus(current);
        var originalReason = task.BlockReason;
        var originalUpdatedAtUtc = task.UpdatedAtUtc;

        Assert.Throws<InvalidOperationException>(() => task.ChangeStatus(
            next,
            next == TaskStatus.Blocked ? "Waiting for input" : null,
            T0.AddMinutes(1)));

        Assert.Equal(current, task.Status);
        Assert.Equal(originalReason, task.BlockReason);
        Assert.Equal(originalUpdatedAtUtc, task.UpdatedAtUtc);
    }

    [Fact]
    public void Task_CannotBeAssignedToAnotherProjectsMilestone()
    {
        var task = ProjectTask.Create(ProjectId, "Implement", now: T0);
        var other = Milestone.Create(Guid.NewGuid(), "Other", now: T0);
        Assert.Throws<InvalidOperationException>(() => task.AssignMilestone(other, T0.AddMinutes(1)));
        Assert.Null(task.MilestoneId);
    }

    [Fact]
    public void Task_RejectsBackdatedChangesWithoutPartialMutation()
    {
        var task = ProjectTask.Create(ProjectId, "Initial", now: T0);
        Assert.Throws<ArgumentOutOfRangeException>(() => task.UpdateDetails("New", null, TaskPriority.High, null, T0.AddSeconds(-1)));
        Assert.Equal("Initial", task.Title);
        Assert.Equal(TaskPriority.Medium, task.Priority);
    }

    [Fact]
    public void Graph_RejectsSelfAndCyclicDependencies()
    {
        var a = ProjectTask.Create(ProjectId, "A", now: T0);
        var b = ProjectTask.Create(ProjectId, "B", now: T0);
        var c = ProjectTask.Create(ProjectId, "C", now: T0);
        var graph = new ProjectTaskGraph(ProjectId, [a, b, c]);
        Assert.Throws<InvalidOperationException>(() => graph.AddDependency(a.Id, a.Id));
        graph.AddDependency(a.Id, b.Id);
        graph.AddDependency(b.Id, c.Id);
        Assert.Throws<InvalidOperationException>(() => graph.AddDependency(c.Id, a.Id));
        Assert.Empty(graph.GetPrerequisites(c.Id));
    }

    [Fact]
    public void Graph_RejectsCrossProjectOrUnknownTasks()
    {
        var a = ProjectTask.Create(ProjectId, "A", now: T0);
        var other = ProjectTask.Create(Guid.NewGuid(), "Other", now: T0);
        Assert.Throws<ArgumentException>(() => new ProjectTaskGraph(ProjectId, [a, other]));
        var graph = new ProjectTaskGraph(ProjectId, [a]);
        Assert.Throws<ArgumentException>(() => graph.AddDependency(a.Id, other.Id));
    }

    [Fact]
    public void Graph_RejectsCyclicPersistedSnapshot()
    {
        var a = ProjectTask.Create(ProjectId, "A", now: T0);
        var b = ProjectTask.Create(ProjectId, "B", now: T0);
        Assert.Throws<InvalidOperationException>(() => new ProjectTaskGraph(
            ProjectId,
            [a, b],
            [(a.Id, b.Id), (b.Id, a.Id)]));
    }

    [Fact]
    public void Graph_RehydratesLongDependencyChainWithoutRecursiveTraversal()
    {
        const int taskCount = 10_000;
        var tasks = Enumerable.Range(0, taskCount)
            .Select(index => ProjectTask.Create(ProjectId, $"Task {index}", now: T0))
            .ToArray();
        var dependencies = Enumerable.Range(1, taskCount - 1)
            .Select(index => (tasks[index].Id, tasks[index - 1].Id));

        var graph = new ProjectTaskGraph(ProjectId, tasks, dependencies);

        Assert.Single(graph.GetPrerequisites(tasks[^1].Id));
        Assert.False(graph.IsReady(tasks[^1].Id));
    }

    [Fact]
    public void Graph_ReadinessRequiresSatisfiedPrerequisites()
    {
        var first = ProjectTask.Create(ProjectId, "First", now: T0);
        var second = ProjectTask.Create(ProjectId, "Second", now: T0);
        var graph = new ProjectTaskGraph(ProjectId, [first, second]);
        graph.AddDependency(second.Id, first.Id);
        Assert.False(graph.IsReady(second.Id));
        first.ChangeStatus(TaskStatus.InProgress, now: T0);
        first.ChangeStatus(TaskStatus.Completed, now: T0.AddMinutes(1));
        Assert.True(graph.IsReady(second.Id));
        second.ChangeStatus(TaskStatus.Blocked, "External approval", T0.AddMinutes(1));
        Assert.False(graph.IsReady(second.Id));
        graph.RemoveDependency(second.Id, first.Id);
        Assert.Empty(graph.GetPrerequisites(second.Id));
    }

    [Fact]
    public void Graph_ExposesReadOnlyDependencySnapshot()
    {
        var a = ProjectTask.Create(ProjectId, "A", now: T0);
        var b = ProjectTask.Create(ProjectId, "B", now: T0);
        var graph = new ProjectTaskGraph(ProjectId, [a, b]);
        graph.AddDependency(a.Id, b.Id);
        var snapshot = graph.GetPrerequisites(a.Id);
        Assert.Single(snapshot);
        Assert.Throws<NotSupportedException>(() => ((ICollection<Guid>)snapshot).Clear());
        Assert.Single(graph.GetPrerequisites(a.Id));
    }

    [Fact]
    public void InvalidEnumValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProjectTask.Create(ProjectId, "A", priority: (TaskPriority)99));
        var milestone = Milestone.Create(ProjectId, "M", now: T0);
        Assert.Throws<ArgumentOutOfRangeException>(() => milestone.ChangeStatus((MilestoneStatus)99, T0.AddMinutes(1)));
    }

    private static ProjectTask CreateTaskInStatus(TaskStatus status)
    {
        var task = ProjectTask.Create(ProjectId, "Transition test", now: T0);
        switch (status)
        {
            case TaskStatus.Planned:
                break;
            case TaskStatus.InProgress:
                task.ChangeStatus(TaskStatus.InProgress, now: T0);
                break;
            case TaskStatus.Blocked:
                task.ChangeStatus(TaskStatus.Blocked, "Waiting", T0);
                break;
            case TaskStatus.Completed:
                task.ChangeStatus(TaskStatus.InProgress, now: T0);
                task.ChangeStatus(TaskStatus.Completed, now: T0);
                break;
            case TaskStatus.Verified:
                task.ChangeStatus(TaskStatus.InProgress, now: T0);
                task.ChangeStatus(TaskStatus.Completed, now: T0);
                task.ChangeStatus(TaskStatus.Verified, now: T0);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        return task;
    }
}
