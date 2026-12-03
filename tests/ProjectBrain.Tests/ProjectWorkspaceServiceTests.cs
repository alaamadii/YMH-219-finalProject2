using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectWorkspaceServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 3, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Workspace_CreateSearchArchiveRestoreAndRestartRemainConsistent()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var service = database.CreateService(T0);
            var alpha = await service.CreateAsync("Alpha project", "First");
            var beta = await service.CreateAsync("Beta project", "Second");
            Assert.Equal(ProjectLifecycle.Planned, alpha.Lifecycle);
            Assert.Equal(1, alpha.Revision);

            var matches = await service.SearchAsync("alpha");
            Assert.Single(matches);
            Assert.Equal(alpha.Id, matches[0].Id);

            var archived = await service.ArchiveAsync(alpha.Id, alpha.Revision);
            Assert.Equal(ProjectLifecycle.Archived, archived.Lifecycle);
            Assert.Equal(2, archived.Revision);
            Assert.Equal(beta.Id, Assert.Single(await service.SearchAsync(null)).Id);
            Assert.Equal(2, (await service.SearchAsync(null, includeArchived: true)).Count);

            var afterRestart = database.CreateService(T0.AddMinutes(1));
            var restored = await afterRestart.RestoreAsync(alpha.Id, archived.Revision);
            Assert.Equal(ProjectLifecycle.OnHold, restored.Lifecycle);
            Assert.Equal(3, restored.Revision);
            Assert.Equal("Alpha project", (await afterRestart.GetAsync(alpha.Id)).Name);
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task Workspace_RejectsStaleUpdatesAndMissingProjects()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var service = database.CreateService(T0);
            var created = await service.CreateAsync("Concurrent");
            var updated = await service.UpdateDetailsAsync(
                created.Id,
                created.Revision,
                "Current",
                "Latest value");
            Assert.Equal(2, updated.Revision);

            await Assert.ThrowsAsync<ProjectConcurrencyException>(() => service.UpdateDetailsAsync(
                created.Id,
                created.Revision,
                "Stale",
                "Must not overwrite"));
            Assert.Equal("Current", (await service.GetAsync(created.Id)).Name);

            var missingId = Guid.NewGuid();
            var missing = await Assert.ThrowsAsync<ProjectNotFoundException>(
                () => service.GetAsync(missingId));
            Assert.Equal(missingId, missing.ProjectId);
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task Search_IsBoundedAndArchivedProjectsRequireExplicitInclusion()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var service = database.CreateService(T0);
            var archived = await service.CreateAsync("Archived search target");
            await service.ArchiveAsync(archived.Id, archived.Revision);

            Assert.Empty(await service.SearchAsync("target"));
            Assert.Single(await service.SearchAsync("target", includeArchived: true));
            await Assert.ThrowsAsync<ArgumentException>(
                () => service.SearchAsync(new string('x', 121)));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => service.SearchAsync(null, limit: 201));
        }
        finally
        {
            database.Dispose();
        }
    }

    private sealed class TestDatabase : IDisposable
    {
        private TestDatabase(string root, ProjectBrainContextFactory factory)
        {
            Root = root;
            Factory = factory;
        }

        private string Root { get; }
        private ProjectBrainContextFactory Factory { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var root = Path.Combine(Path.GetTempPath(), "projectbrain-workspace-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "app.db");
            await LocalDatabase.InitializeAsync(path);
            return new TestDatabase(root, new ProjectBrainContextFactory(path));
        }

        public ProjectWorkspaceService CreateService(DateTimeOffset now) => new(
            new SqliteProjectRepository(Factory),
            new ProjectAggregateStore(Factory),
            new FixedTimeProvider(now));

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(Root, true);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
