using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Planning;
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
    public async Task Update_PreservesIdentityAndRejectsSameTimestampStaleChanges()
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
            var firstSnapshot = await store.LoadAsync(project.Id, task.Id);
            var staleSnapshot = await store.LoadAsync(project.Id, task.Id);
            Assert.NotNull(firstSnapshot);
            Assert.NotNull(staleSnapshot);
            Assert.Equal(1, firstSnapshot.Revision);

            firstSnapshot.Aggregate.UpdateDetails("Updated", "", TaskPriority.High, null, T0);
            var nextRevision = await store.SaveAsync(firstSnapshot.Aggregate, firstSnapshot.Revision);
            Assert.Equal(2, nextRevision);

            staleSnapshot.Aggregate.UpdateDetails("Stale", "", TaskPriority.Low, null, T0);
            await Assert.ThrowsAsync<TaskConcurrencyException>(
                () => store.SaveAsync(staleSnapshot.Aggregate, staleSnapshot.Revision));

            var persisted = await store.LoadAsync(project.Id, task.Id);
            Assert.NotNull(persisted);
            Assert.Equal(task.Id, persisted.Aggregate.Id);
            Assert.Equal("Updated", persisted.Aggregate.Title);
            Assert.Equal(TaskPriority.High, persisted.Aggregate.Priority);
            Assert.Equal(T0, persisted.Aggregate.UpdatedAtUtc);
            Assert.Equal(2, persisted.Revision);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Update_RejectsArchivedParentAndMissingTask()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-task-guards-" + Guid.NewGuid().ToString("N"));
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
            var snapshot = await store.LoadAsync(project.Id, task.Id);
            Assert.NotNull(snapshot);
            snapshot.Aggregate.UpdateDetails("Changed", "", TaskPriority.High, null, T0.AddMinutes(1));

            await using (var db = factory.CreateDbContext())
            {
                await db.Projects.Where(p => p.Id == project.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(
                        p => p.Lifecycle,
                        (int)ProjectLifecycle.Archived));
            }
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => store.SaveAsync(snapshot.Aggregate, snapshot.Revision));

            await using (var db = factory.CreateDbContext())
            {
                await db.Projects.Where(p => p.Id == project.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(
                        p => p.Lifecycle,
                        (int)ProjectLifecycle.Active));
                await db.Tasks.Where(t => t.Id == task.Id).ExecuteDeleteAsync();
            }
            await Assert.ThrowsAsync<TaskConcurrencyException>(
                () => store.SaveAsync(snapshot.Aggregate, snapshot.Revision));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }
}
