using System.Diagnostics;
using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Dashboard;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;
using Xunit.Abstractions;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Tests;

public sealed class ProjectDashboardServiceTests(ITestOutputHelper output)
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Dashboard_ComposesTruthfulProjectScopedProgressBlockersActionsAndActivity()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var first = SoftwareProject.Create("First", now: T0);
            var second = SoftwareProject.Create("Second", now: T0);
            var projects = new SqliteProjectRepository(database.Factory);
            await projects.AddAsync(first);
            await projects.AddAsync(second);
            var tasks = new SqliteTaskStore(database.Factory);
            var planned = ProjectTask.Create(first.Id, "Planned", priority: TaskPriority.High, now: T0);
            var blocked = ProjectTask.Create(first.Id, "Blocked", priority: TaskPriority.Critical, now: T0);
            blocked.ChangeStatus(PlanningTaskStatus.Blocked, "Waiting for approval", T0);
            var completed = ProjectTask.Create(first.Id, "Completed", now: T0);
            completed.ChangeStatus(PlanningTaskStatus.InProgress, now: T0);
            completed.ChangeStatus(PlanningTaskStatus.Completed, now: T0);
            var verified = ProjectTask.Create(first.Id, "Verified", now: T0);
            verified.ChangeStatus(PlanningTaskStatus.InProgress, now: T0);
            verified.ChangeStatus(PlanningTaskStatus.Completed, now: T0);
            verified.ChangeStatus(PlanningTaskStatus.Verified, now: T0);
            await tasks.AddAsync(planned);
            await tasks.AddAsync(blocked);
            await tasks.AddAsync(completed);
            await tasks.AddAsync(verified);
            await tasks.AddAsync(ProjectTask.Create(second.Id, "Foreign", now: T0));
            var phaseStore = new SqliteProjectDevelopmentPhaseStore(database.Factory);
            var firstPhase = await phaseStore.LoadAsync(first.Id);
            Assert.NotNull(firstPhase);
            firstPhase.Aggregate.ChangePhase(ProjectDevelopmentPhase.Requirements, T0.AddMinutes(1));
            await phaseStore.SaveAsync(firstPhase.Aggregate, firstPhase.Revision);

            var service = CreateService(database);
            var dashboard = await service.GetAsync(first.Id);

            Assert.Equal(first.Id, dashboard.Project.Id);
            Assert.Equal(ProjectDevelopmentPhase.Requirements, dashboard.DevelopmentPhase);
            Assert.Equal(ProjectDevelopmentPhase.Unknown, (await service.GetAsync(second.Id)).DevelopmentPhase);
            Assert.Equal(T0.AddMinutes(1), dashboard.LastUpdatedAtUtc);
            Assert.True(dashboard.PlanningDataComplete);
            Assert.Null(dashboard.MissingDataReason);
            Assert.NotNull(dashboard.Progress);
            Assert.Equal(4, dashboard.Progress.Total);
            Assert.Equal(1, dashboard.Progress.Completed);
            Assert.Equal(1, dashboard.Progress.Verified);
            Assert.Equal(50m, dashboard.Progress.CompletionPercent);
            Assert.Single(dashboard.Blockers);
            Assert.Equal(blocked.Id, dashboard.Blockers[0].Id);
            Assert.Contains(dashboard.NextActions, item => item.TaskId == planned.Id);
            Assert.Contains(dashboard.NextActions, item => item.TaskId == blocked.Id);
            Assert.All(dashboard.RecentActivity, item => Assert.Equal(first.Id, item.ProjectId));
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task Dashboard_UsesExplicitEmptyAndBoundedStates()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var project = SoftwareProject.Create("Empty", now: T0);
            await new SqliteProjectRepository(database.Factory).AddAsync(project);
            var service = CreateService(database);

            var dashboard = await service.GetAsync(project.Id);

            Assert.NotNull(dashboard.Progress);
            Assert.Equal(0, dashboard.Progress.Total);
            Assert.Null(dashboard.Progress.CompletionPercent);
            Assert.Empty(dashboard.Blockers);
            Assert.Empty(dashboard.NextActions);
            Assert.Equal(project.UpdatedAtUtc, dashboard.LastUpdatedAtUtc);
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetAsync(project.Id, 101));
            await Assert.ThrowsAsync<ProjectBrain.Application.Projects.ProjectNotFoundException>(
                () => service.GetAsync(Guid.NewGuid()));
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task Dashboard_RepresentativeDatasetLoadsBelowProvisionalThreeSecondTarget()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var project = SoftwareProject.Create("Benchmark", now: T0);
            await new SqliteProjectRepository(database.Factory).AddAsync(project);
            await using (var db = database.Factory.CreateDbContext())
            {
                db.Milestones.AddRange(Enumerable.Range(0, 20).Select(index => new MilestoneRow
                {
                    Id = Guid.NewGuid(),
                    ProjectId = project.Id,
                    Title = $"Milestone {index:D2}",
                    Description = "Representative milestone",
                    Status = index % 3,
                    CreatedAtUtc = T0,
                    UpdatedAtUtc = T0,
                    Revision = 1
                }));
                db.Tasks.AddRange(Enumerable.Range(0, 150).Select(index => new TaskRow
                {
                    Id = Guid.NewGuid(),
                    ProjectId = project.Id,
                    Title = $"Task {index:D3}",
                    Description = "Representative dashboard task",
                    Status = index % 5,
                    Priority = index % 4,
                    BlockReason = index % 5 == (int)PlanningTaskStatus.Blocked ? "Representative blocker" : null,
                    DueAtUtc = T0.AddDays(index % 30),
                    CreatedAtUtc = T0,
                    UpdatedAtUtc = T0,
                    Revision = 1
                }));
                await db.SaveChangesAsync();
            }

            var service = CreateService(database);
            await service.GetAsync(project.Id);
            var stopwatch = Stopwatch.StartNew();
            var dashboard = await service.GetAsync(project.Id);
            stopwatch.Stop();
            output.WriteLine($"Representative dashboard query: {stopwatch.Elapsed.TotalMilliseconds:F2} ms");

            Assert.True(dashboard.PlanningDataComplete);
            Assert.Equal(150, dashboard.Progress!.Total);
            Assert.True(
                stopwatch.Elapsed < TimeSpan.FromSeconds(3),
                $"Dashboard query took {stopwatch.Elapsed.TotalMilliseconds:F2} ms.");
        }
        finally
        {
            database.Dispose();
        }
    }

    private static ProjectDashboardService CreateService(TestDatabase database) => new(
        new SqliteProjectRepository(database.Factory),
        new SqliteMilestoneStore(database.Factory),
        new SqliteTaskStore(database.Factory),
        new SqliteActivityEventStore(database.Factory),
        new SqliteProjectDevelopmentPhaseStore(database.Factory));

    private sealed class TestDatabase : IDisposable
    {
        private TestDatabase(string root, string path)
        {
            Root = root;
            Factory = new ProjectBrainContextFactory(path);
        }

        public string Root { get; }
        public ProjectBrainContextFactory Factory { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var root = Path.Combine(
                Path.GetTempPath(),
                "projectbrain-dashboard-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "app.db");
            await LocalDatabase.InitializeAsync(path);
            return new TestDatabase(root, path);
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(Root, true);
        }
    }
}
