using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectAggregateStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rehydrate_PreservesIdentityStateAndTimestamps()
    {
        var id = Guid.NewGuid();
        var restored = SoftwareProject.Rehydrate(id, "Project", "Description",
            ProjectLifecycle.Archived, T0, T0.AddHours(1));
        Assert.Equal(id, restored.Id);
        Assert.Equal(ProjectLifecycle.Archived, restored.Lifecycle);
        Assert.Equal(T0, restored.CreatedAtUtc);
        Assert.Equal(T0.AddHours(1), restored.UpdatedAtUtc);
        Assert.Throws<ArgumentException>(() => SoftwareProject.Rehydrate(Guid.Empty, "A", "", ProjectLifecycle.Planned, T0, T0));
        Assert.Throws<ArgumentException>(() => SoftwareProject.Rehydrate(id, "A", "", ProjectLifecycle.Planned, T0.AddHours(1), T0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SoftwareProject.Rehydrate(id, "A", "", (ProjectLifecycle)999, T0, T0));
    }

    [Fact]
    public async Task Save_PersistsValidChangeAndRejectsStaleWriter()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-concurrency-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "projectbrain.db");
        try
        {
            await LocalDatabase.InitializeAsync(path);
            var factory = new ProjectBrainContextFactory(path);
            var repository = new SqliteProjectRepository(factory);
            var store = new ProjectAggregateStore(factory);
            var project = SoftwareProject.Create("Original", now: T0);
            await repository.AddAsync(project);
            var first = await store.LoadAsync(project.Id);
            var stale = await store.LoadAsync(project.Id);
            Assert.NotNull(first);
            Assert.NotNull(stale);
            first.UpdateDetails("New", "Updated", T0.AddMinutes(1));
            await store.SaveAsync(first, T0);
            stale.UpdateDetails("Old writer", "", T0.AddMinutes(2));
            await Assert.ThrowsAsync<ProjectConcurrencyException>(() => store.SaveAsync(stale, T0));
            var persisted = await store.LoadAsync(project.Id);
            Assert.NotNull(persisted);
            Assert.Equal("New", persisted.Name);
            Assert.Equal(T0.AddMinutes(1), persisted.UpdatedAtUtc);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }
}
