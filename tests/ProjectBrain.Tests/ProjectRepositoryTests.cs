using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectRepositoryTests
{
    [Fact]
    public async Task AddAndRead_UsesPersistedDataAcrossContexts()
    {
        var (directory, path) = await CreateDatabaseAsync();
        try
        {
            var repo = new SqliteProjectRepository(new ProjectBrainContextFactory(path));
            var project = SoftwareProject.Create(" Test project ", "Local-first");
            await repo.AddAsync(project);
            var found = await repo.GetAsync(project.Id);
            Assert.NotNull(found);
            Assert.Equal(project.Id, found.Id);
            Assert.Equal("Test project", found.Name);
            Assert.Equal("Local-first", found.Description);
            Assert.Equal(project.Lifecycle, found.Lifecycle);
            Assert.Equal(1, found.Revision);
        }
        finally { Cleanup(directory); }
    }

    [Fact]
    public async Task List_IsStableAndBounded()
    {
        var (directory, path) = await CreateDatabaseAsync();
        try
        {
            var repo = new SqliteProjectRepository(new ProjectBrainContextFactory(path));
            await repo.AddAsync(SoftwareProject.Create("Zulu"));
            await repo.AddAsync(SoftwareProject.Create("Alpha"));
            var page = await repo.ListAsync(1);
            Assert.Single(page);
            Assert.Equal("Alpha", page[0].Name);
            Assert.Single(await repo.ListAsync(1, 1));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.ListAsync(201));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repo.ListAsync(1, -1));
        }
        finally { Cleanup(directory); }
    }

    [Fact]
    public async Task DuplicateProjectId_IsRejectedByDatabase()
    {
        var (directory, path) = await CreateDatabaseAsync();
        try
        {
            var repo = new SqliteProjectRepository(new ProjectBrainContextFactory(path));
            var project = SoftwareProject.Create("Unique");
            await repo.AddAsync(project);
            await Assert.ThrowsAsync<DbUpdateException>(() => repo.AddAsync(project));
            Assert.Single(await repo.ListAsync());
        }
        finally { Cleanup(directory); }
    }

    private static async Task<(string Directory, string Path)> CreateDatabaseAsync()
    {
        var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "projectbrain-repository-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        var path = System.IO.Path.Combine(directory, "app.db");
        await LocalDatabase.InitializeAsync(path);
        return (directory, path);
    }

    private static void Cleanup(string directory)
    {
        SqliteConnection.ClearAllPools();
        if (System.IO.Directory.Exists(directory)) System.IO.Directory.Delete(directory, true);
    }
}
