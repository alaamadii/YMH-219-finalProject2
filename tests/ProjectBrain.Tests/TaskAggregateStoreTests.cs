using Microsoft.Data.Sqlite;
using ProjectBrain.Domain.Planning;
using TaskStatus = ProjectBrain.Domain.Planning.TaskStatus;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class TaskAggregateStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rehydrate_ValidatesIdentityAndBlockedState()
    {
        var id = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var task = ProjectTask.Rehydrate(id, projectId, null, "A", "",
            TaskStatus.Blocked, TaskPriority.High, "Waiting", null, T0, T0.AddMinutes(1));
        Assert.Equal(id, task.Id);
        Assert.Equal(projectId, task.ProjectId);
        Assert.Equal(TaskStatus.Blocked, task.Status);
        Assert.Equal("Waiting", task.BlockReason);
        Assert.Throws<ArgumentException>(() => ProjectTask.Rehydrate(id, projectId, null, "A", "",
            TaskStatus.Blocked, TaskPriority.High, null, null, T0, T0));
        Assert.Throws<ArgumentException>(() => ProjectTask.Rehydrate(Guid.Empty, projectId, null, "A", "",
            TaskStatus.Planned, TaskPriority.Medium, null, null, T0, T0));
    }

    [Fact]
    public async Task Update_PreservesIdentityAndRejectsStaleChanges()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-task-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "app.db");
        try
        {
            await LocalDatabase.InitializeAsync(path);
            var factory = new ProjectBrainContextFactory(path);
            var project = SoftwareProject.Create("Test", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            var task = ProjectTask.Create(project.Id, "Original", now: T0);
            await new SqliteTaskStore(factory).AddAsync(task);
            var store = new TaskAggregateStore(factory);
            var first = await store.LoadAsync(project.Id, task.Id);
            var stale = await store.LoadAsync(project.Id, task.Id);
            Assert.NotNull(first);
            Assert.NotNull(stale);
            first.UpdateDetails("Updated", "", TaskPriority.High, null, T0.AddMinutes(1));
            await store.SaveAsync(first, T0);
            stale.UpdateDetails("Stale", "", TaskPriority.Low, null, T0.AddMinutes(2));
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(stale, T0));
            var persisted = await store.LoadAsync(project.Id, task.Id);
            Assert.NotNull(persisted);
            Assert.Equal(task.Id, persisted.Id);
            Assert.Equal("Updated", persisted.Title);
            Assert.Equal(TaskPriority.High, persisted.Priority);
            Assert.Equal(T0.AddMinutes(1), persisted.UpdatedAtUtc);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }
}
