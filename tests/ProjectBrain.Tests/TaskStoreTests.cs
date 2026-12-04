using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class TaskStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Dependencies_ArePersistentIdempotentAndCycleSafe()
    {
        var (root, path) = await SetupAsync();
        try
        {
            var factory = new ProjectBrainContextFactory(path);
            var store = new SqliteTaskStore(factory);
            var project = SoftwareProject.Create("Main", now: T0);
            var repository = new SqliteProjectRepository(factory);
            await repository.AddAsync(project);
            var a = ProjectTask.Create(project.Id, "A", now: T0);
            var b = ProjectTask.Create(project.Id, "B", now: T0);
            var c = ProjectTask.Create(project.Id, "C", now: T0);
            await store.AddAsync(a);
            await store.AddAsync(b);
            await store.AddAsync(c);
            Assert.Equal(3, (await store.ListAsync(project.Id)).Count);
            Assert.True(await store.AddDependencyAsync(project.Id, a.Id, b.Id));
            Assert.False(await store.AddDependencyAsync(project.Id, a.Id, b.Id));
            Assert.True(await store.AddDependencyAsync(project.Id, b.Id, c.Id));
            var dependencies = await store.ListDependenciesAsync(project.Id);
            Assert.Equal(2, dependencies.Count);
            Assert.Contains(dependencies, dependency =>
                dependency.TaskId == a.Id && dependency.PrerequisiteId == b.Id);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => store.AddDependencyAsync(project.Id, c.Id, a.Id));
            await using var db = factory.CreateDbContext();
            Assert.Equal(2, await db.TaskDependencies.CountAsync());
            Assert.True(await store.RemoveDependencyAsync(project.Id, b.Id, c.Id));
            Assert.False(await store.RemoveDependencyAsync(project.Id, b.Id, c.Id));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task RejectsCrossProjectAndArchivedProjectWrites()
    {
        var (root, path) = await SetupAsync();
        try
        {
            var factory = new ProjectBrainContextFactory(path);
            var repo = new SqliteProjectRepository(factory);
            var store = new SqliteTaskStore(factory);
            var first = SoftwareProject.Create("First", now: T0);
            var second = SoftwareProject.Create("Second", now: T0);
            await repo.AddAsync(first);
            await repo.AddAsync(second);
            var a = ProjectTask.Create(first.Id, "A", now: T0);
            var b = ProjectTask.Create(second.Id, "B", now: T0);
            await store.AddAsync(a);
            await store.AddAsync(b);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => store.AddDependencyAsync(first.Id, a.Id, b.Id));
            await using (var db = factory.CreateDbContext())
            {
                var row = await db.Projects.SingleAsync(p => p.Id == first.Id);
                row.Lifecycle = (int)ProjectLifecycle.Archived;
                await db.SaveChangesAsync();
            }
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => store.AddAsync(ProjectTask.Create(first.Id, "Archived", now: T0)));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => store.AddDependencyAsync(first.Id, a.Id, a.Id == b.Id ? Guid.NewGuid() : b.Id));
            await using var check = factory.CreateDbContext();
            Assert.Empty(await check.TaskDependencies.ToListAsync());
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task ConcurrentOpposingDependencies_CannotCreateCycle()
    {
        var (root, path) = await SetupAsync();
        try
        {
            var factory = new ProjectBrainContextFactory(path);
            var repository = new SqliteProjectRepository(factory);
            var store = new SqliteTaskStore(factory);
            var project = SoftwareProject.Create("Concurrent", now: T0);
            await repository.AddAsync(project);
            var a = ProjectTask.Create(project.Id, "A", now: T0);
            var b = ProjectTask.Create(project.Id, "B", now: T0);
            await store.AddAsync(a);
            await store.AddAsync(b);

            async Task<bool> TryAddAsync(Guid taskId, Guid prerequisiteId)
            {
                try
                {
                    return await store.AddDependencyAsync(project.Id, taskId, prerequisiteId);
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }

            var results = await Task.WhenAll(
                TryAddAsync(a.Id, b.Id),
                TryAddAsync(b.Id, a.Id));

            Assert.Single(results, result => result);
            await using var db = factory.CreateDbContext();
            Assert.Equal(1, await db.TaskDependencies.CountAsync());
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task DependencyCycleCheck_HandlesLongPersistedChain()
    {
        const int taskCount = 2_000;
        var (root, path) = await SetupAsync();
        try
        {
            var factory = new ProjectBrainContextFactory(path);
            var project = SoftwareProject.Create("Large graph", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            var tasks = Enumerable.Range(0, taskCount)
                .Select(index => ProjectTask.Create(project.Id, $"Task {index}", now: T0))
                .ToArray();
            await using (var db = factory.CreateDbContext())
            {
                db.Tasks.AddRange(tasks.Select(task => new TaskRow
                {
                    Id = task.Id,
                    ProjectId = project.Id,
                    Title = task.Title,
                    Description = task.Description,
                    Status = (int)task.Status,
                    Priority = (int)task.Priority,
                    CreatedAtUtc = task.CreatedAtUtc,
                    UpdatedAtUtc = task.UpdatedAtUtc
                }));
                db.TaskDependencies.AddRange(Enumerable.Range(1, taskCount - 1)
                    .Select(index => new TaskDependencyRow
                    {
                        ProjectId = project.Id,
                        TaskId = tasks[index].Id,
                        PrerequisiteId = tasks[index - 1].Id
                    }));
                await db.SaveChangesAsync();
            }

            var store = new SqliteTaskStore(factory);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                store.AddDependencyAsync(project.Id, tasks[0].Id, tasks[^1].Id));
        }
        finally { Cleanup(root); }
    }

    private static async Task<(string Root, string Path)> SetupAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-task-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "app.db");
        await LocalDatabase.InitializeAsync(path);
        return (root, path);
    }

    private static void Cleanup(string root)
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(root, true);
    }
}
