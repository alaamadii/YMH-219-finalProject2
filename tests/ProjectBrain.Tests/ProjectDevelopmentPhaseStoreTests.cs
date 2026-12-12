using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectDevelopmentPhaseStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AddProject_CreatesUnknownPhaseThatSurvivesRestart()
    {
        var (root, path) = await CreateDatabaseAsync();
        try
        {
            var project = SoftwareProject.Create("Phase project", now: T0);
            await new SqliteProjectRepository(new ProjectBrainContextFactory(path)).AddAsync(project);

            var reopenedStore = new SqliteProjectDevelopmentPhaseStore(
                new ProjectBrainContextFactory(path));
            var persisted = await reopenedStore.LoadAsync(project.Id);

            Assert.NotNull(persisted);
            Assert.Equal(project.Id, persisted.Aggregate.ProjectId);
            Assert.Equal(ProjectDevelopmentPhase.Unknown, persisted.Aggregate.Phase);
            Assert.Equal(T0, persisted.Aggregate.UpdatedAtUtc);
            Assert.Equal(1, persisted.Revision);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Save_RoundTripsPhaseAndRejectsStaleRevisionWithoutMutation()
    {
        var (root, path) = await CreateDatabaseAsync();
        try
        {
            var factory = new ProjectBrainContextFactory(path);
            var project = SoftwareProject.Create("Phase project", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            var store = new SqliteProjectDevelopmentPhaseStore(factory);
            var first = await store.LoadAsync(project.Id);
            var stale = await store.LoadAsync(project.Id);
            Assert.NotNull(first);
            Assert.NotNull(stale);

            first.Aggregate.ChangePhase(ProjectDevelopmentPhase.Requirements, T0.AddMinutes(1));
            Assert.Equal(2, await store.SaveAsync(first.Aggregate, first.Revision));

            stale.Aggregate.ChangePhase(ProjectDevelopmentPhase.Requirements, T0.AddMinutes(2));
            await Assert.ThrowsAsync<ProjectConcurrencyException>(() =>
                store.SaveAsync(stale.Aggregate, stale.Revision));

            var reopened = await new SqliteProjectDevelopmentPhaseStore(
                new ProjectBrainContextFactory(path)).LoadAsync(project.Id);
            Assert.NotNull(reopened);
            Assert.Equal(ProjectDevelopmentPhase.Requirements, reopened.Aggregate.Phase);
            Assert.Equal(T0.AddMinutes(1), reopened.Aggregate.UpdatedAtUtc);
            Assert.Equal(2, reopened.Revision);

            await using var db = new ProjectBrainDbContext(LocalDatabase.Options(path));
            var events = await db.ActivityEvents.AsNoTracking()
                .Where(item => item.ProjectId == project.Id)
                .OrderBy(item => item.OccurredAtUtcTicks)
                .ToListAsync();
            Assert.Equal(2, events.Count);
            Assert.Equal("Project development phase changed to Requirements.", events[^1].Summary);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Save_RejectsArchivedProjectAndPreservesPhase()
    {
        var (root, path) = await CreateDatabaseAsync();
        try
        {
            var factory = new ProjectBrainContextFactory(path);
            var project = SoftwareProject.Create("Archived", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            var store = new SqliteProjectDevelopmentPhaseStore(factory);
            var phase = await store.LoadAsync(project.Id);
            Assert.NotNull(phase);
            phase.Aggregate.ChangePhase(ProjectDevelopmentPhase.Requirements, T0.AddMinutes(1));
            await using (var db = new ProjectBrainDbContext(LocalDatabase.Options(path)))
            {
                await db.Projects.Where(item => item.Id == project.Id).ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        item => item.Lifecycle,
                        (int)ProjectLifecycle.Archived));
            }

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                store.SaveAsync(phase.Aggregate, phase.Revision));

            var persisted = await store.LoadAsync(project.Id);
            Assert.NotNull(persisted);
            Assert.Equal(ProjectDevelopmentPhase.Unknown, persisted.Aggregate.Phase);
            Assert.Equal(1, persisted.Revision);
        }
        finally
        {
            Cleanup(root);
        }
    }

    private static async Task<(string Root, string Path)> CreateDatabaseAsync()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "projectbrain-phase-store-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "projectbrain.db");
        await LocalDatabase.InitializeAsync(path);
        return (root, path);
    }

    private static void Cleanup(string root)
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
