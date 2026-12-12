using ProjectBrain.Domain.Planning;
using TaskStatus = ProjectBrain.Domain.Planning.TaskStatus;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectProgressTests
{
    private static readonly Guid ProjectId = Guid.Parse("f07d85bb-ced9-4480-a80f-caa4c4c899a1");
    private static readonly DateTimeOffset T0 = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EmptyProject_HasUnknownPercentNotFakeZeroOrHundred()
    {
        var result = ProjectProgressCalculator.Calculate(ProjectId, []);
        Assert.Equal(0, result.Total);
        Assert.Null(result.CompletionPercent);
        Assert.Null(result.VerificationPercent);
    }

    [Fact]
    public void CalculatesCompletionAndVerificationSeparately()
    {
        var planned = ProjectTask.Create(ProjectId, "Planned", now: T0);
        var blocked = ProjectTask.Create(ProjectId, "Blocked", now: T0);
        blocked.ChangeStatus(TaskStatus.Blocked, "Waiting", T0.AddMinutes(1));
        var completed = ProjectTask.Create(ProjectId, "Completed", now: T0);
        completed.ChangeStatus(TaskStatus.InProgress, now: T0);
        completed.ChangeStatus(TaskStatus.Completed, now: T0.AddMinutes(1));
        var verified = ProjectTask.Create(ProjectId, "Verified", now: T0);
        verified.ChangeStatus(TaskStatus.InProgress, now: T0);
        verified.ChangeStatus(TaskStatus.Completed, now: T0.AddMinutes(1));
        verified.ChangeStatus(TaskStatus.Verified, now: T0.AddMinutes(2));
        var result = ProjectProgressCalculator.Calculate(ProjectId, [planned, blocked, completed, verified]);
        Assert.Equal(4, result.Total);
        Assert.Equal(1, result.Blocked);
        Assert.Equal(1, result.Completed);
        Assert.Equal(1, result.Verified);
        Assert.Equal(2, result.Finished);
        Assert.Equal(2, result.Outstanding);
        Assert.Equal(50m, result.CompletionPercent);
        Assert.Equal(25m, result.VerificationPercent);
    }

    [Fact]
    public void ReopeningWorkReducesProgress()
    {
        var task = ProjectTask.Create(ProjectId, "Reopen", now: T0);
        task.ChangeStatus(TaskStatus.InProgress, now: T0);
        task.ChangeStatus(TaskStatus.Completed, now: T0.AddMinutes(1));
        Assert.Equal(100m, ProjectProgressCalculator.Calculate(ProjectId, [task]).CompletionPercent);
        task.ChangeStatus(TaskStatus.InProgress, now: T0.AddMinutes(2));
        Assert.Equal(0m, ProjectProgressCalculator.Calculate(ProjectId, [task]).CompletionPercent);
    }

    [Fact]
    public void RejectsCrossProjectTasksAndDuplicateIds()
    {
        var task = ProjectTask.Create(ProjectId, "A", now: T0);
        var foreign = ProjectTask.Create(Guid.NewGuid(), "Foreign", now: T0);
        Assert.Throws<ArgumentException>(() => ProjectProgressCalculator.Calculate(ProjectId, [task, foreign]));
        Assert.Throws<ArgumentException>(() => ProjectProgressCalculator.Calculate(ProjectId, [task, task]));
        Assert.Throws<ArgumentException>(() => ProjectProgressCalculator.Calculate(Guid.Empty, []));
    }

    [Fact]
    public void InputSnapshotIsEnumeratedOnce()
    {
        var task = ProjectTask.Create(ProjectId, "A", now: T0);
        var result = ProjectProgressCalculator.Calculate(ProjectId, new SinglePassEnumerable(task));
        Assert.Equal(1, result.Total);
    }

    private sealed class SinglePassEnumerable(ProjectTask task) : IEnumerable<ProjectTask>
    {
        private bool _used;
        public IEnumerator<ProjectTask> GetEnumerator()
        {
            if (_used) throw new InvalidOperationException("Enumerated twice");
            _used = true;
            yield return task;
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
