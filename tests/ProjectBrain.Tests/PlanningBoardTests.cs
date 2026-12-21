using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;
using Status = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Tests;

public sealed class PlanningBoardTests
{
    [Fact]
    public async Task TaskPlanAndBoardPersistWithoutBypassingTransitionsOrVerification()
    {
        using var db = await WorkspaceApplicationServiceTests.TestDatabase.CreateAsync();
        var projects = new SqliteProjectRepository(db.Factory);
        var project = SoftwareProject.Create("Board");
        var other = SoftwareProject.Create("Other");
        await projects.AddAsync(project);
        await projects.AddAsync(other);
        var id = project.Id;
        PlanningWorkspaceService Open() => new(new SqliteMilestoneStore(db.Factory),
            new SqliteTaskStore(db.Factory), new TaskAggregateStore(db.Factory));
        var service = Open();
        var due = DateTimeOffset.UtcNow.AddDays(-2);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var milestone = await service.CreateMilestoneAsync(id, "Ship", "", due);
        milestone = await service.UpdateMilestoneAsync(id, milestone.Id, milestone.Revision, "Release", "Deliver", due);
        Assert.Equal("Release", (await Open().GetMilestoneAsync(id, milestone.Id)).Title);
        Assert.Empty(await Open().ListMilestonesAsync(other.Id));
        var plan = new TaskPlan(today.AddDays(-5), 2.5m, "Offline", "[x] Design\n[ ] Review", true);
        var task = await service.CreateTaskAsync(id, "Build", "", TaskPriority.Critical, due, milestone.Id, plan);
        Assert.Equal(BoardColumn.Backlog, task.Column);
        Assert.Equal("1/2", task.SubtaskProgress);
        Assert.True(task.IsOverdue(today));
        Assert.True(milestone.Progress([task], today).Overdue);
        Assert.Equal(plan, Assert.Single(await Open().ListTasksAsync(id)).Plan);
        Assert.Empty(await Open().ListTasksAsync(other.Id));
        await Assert.ThrowsAsync<PlanningItemNotFoundException>(() =>
            service.MoveTaskAsync(other.Id, task.Id, task.Revision, BoardColumn.ToDo));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.MoveTaskAsync(id, task.Id, task.Revision, BoardColumn.Done));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.MoveTaskAsync(id, task.Id, task.Revision, BoardColumn.Blocked));
        task = await service.MoveTaskAsync(id, task.Id, task.Revision, BoardColumn.ToDo);
        Assert.Equal(Status.Planned, task.Status);
        Assert.Equal(BoardColumn.ToDo, (await Open().GetTaskAsync(id, task.Id)).Column);
        task = await service.MoveTaskAsync(id, task.Id, task.Revision, BoardColumn.Blocked, "Access");
        task = await service.MoveTaskAsync(id, task.Id, task.Revision, BoardColumn.InProgress);
        Assert.Null(task.BlockReason);
        task = await service.UpdateTaskAsync(id, task.Id, task.Revision, "Updated", "Changes", TaskPriority.High,
            due, task.Plan.ToggleSubtask(1));
        task = await service.MoveTaskAsync(id, task.Id, task.Revision, BoardColumn.Done);
        Assert.Equal(Status.Completed, task.Status);
        Assert.False(task.IsOverdue(today));
        Assert.Equal((1, 1, 100, false), milestone.Progress([task], today));
        task = await service.ChangeTaskStatusAsync(id, task.Id, task.Revision, Status.Verified);
        Assert.Equal(BoardColumn.Done, task.Column);
        Assert.Equal("2/2", (await Open().GetTaskAsync(id, task.Id)).SubtaskProgress);
        var second = await service.CreateTaskAsync(id, "Review", milestoneId: milestone.Id);
        Assert.Equal(50, milestone.Progress(await Open().ListTasksAsync(id), today).Percent);
        await service.AddDependencyAsync(id, second.Id, task.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddDependencyAsync(id, task.Id, second.Id));
        await service.RemoveDependencyAsync(id, second.Id, task.Id);
        var archive = new SqliteProjectContentArchiveStore(db.Factory);
        Assert.True(await archive.SetArchivedAsync(id, ProjectContentType.Task, task.Id, true, DateTimeOffset.UtcNow));
        Assert.Single(await service.ListTasksAsync(id));
        Assert.True(await archive.SetArchivedAsync(id, ProjectContentType.Task, task.Id, false, DateTimeOffset.UtcNow));
        Assert.Equal(task.Plan, (await Open().GetTaskAsync(id, task.Id)).Plan);
    }

    [Fact]
    public void RejectsInvalidTaskMetadata()
    {
        Assert.Throws<ArgumentException>(() => new TaskPlan(EstimatedHours: 0).Validate(null));
        Assert.Throws<ArgumentException>(() => new TaskPlan(Checklist: "[x]").Validate(null));
        Assert.Throws<ArgumentException>(() => new TaskPlan(DateOnly.MaxValue).Validate(DateTimeOffset.UtcNow));
    }
}
