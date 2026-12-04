using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Activity;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ActivityTimelineTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ActivityEvent_RehydratePreservesFactAndRejectsInvalidState()
    {
        var id = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var relatedId = Guid.NewGuid();

        var item = ActivityEvent.Rehydrate(
            id,
            projectId,
            ActivityKind.Updated,
            ActivityEntityType.Task,
            relatedId,
            ActivityOrigin.UserAction,
            " Task updated. ",
            T0);

        Assert.Equal(id, item.Id);
        Assert.Equal(projectId, item.ProjectId);
        Assert.Equal(relatedId, item.RelatedEntityId);
        Assert.Equal("Task updated.", item.Summary);
        Assert.Throws<ArgumentException>(() => ActivityEvent.Rehydrate(
            Guid.Empty, projectId, ActivityKind.Created, ActivityEntityType.Project,
            projectId, ActivityOrigin.UserAction, "Created", T0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActivityEvent.Rehydrate(
            Guid.NewGuid(), projectId, (ActivityKind)99, ActivityEntityType.Project,
            projectId, ActivityOrigin.UserAction, "Created", T0));
        Assert.Throws<ArgumentException>(() => ActivityEvent.Rehydrate(
            Guid.NewGuid(), projectId, ActivityKind.Created, ActivityEntityType.Project,
            projectId, ActivityOrigin.UserAction, "", T0));
        Assert.Throws<ArgumentException>(() => ActivityEvent.Rehydrate(
            Guid.NewGuid(), projectId, ActivityKind.Created, ActivityEntityType.Project,
            projectId, ActivityOrigin.UserAction, "Created", T0.ToOffset(TimeSpan.FromHours(3))));
    }

    [Fact]
    public async Task Mutations_RecordProjectScopedFilterableEventsThatSurviveRestart()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var projects = new SqliteProjectRepository(database.Factory);
            var first = SoftwareProject.Create("First", now: T0);
            var second = SoftwareProject.Create("Second", now: T0);
            await projects.AddAsync(first);
            await projects.AddAsync(second);

            var milestone = Milestone.Create(first.Id, "MVP", now: T0.AddMinutes(1));
            await new SqliteMilestoneStore(database.Factory).AddAsync(milestone);
            var tasks = new SqliteTaskStore(database.Factory);
            var prerequisite = ProjectTask.Create(first.Id, "Foundation", now: T0.AddMinutes(2));
            var task = ProjectTask.Create(first.Id, "Feature", now: T0.AddMinutes(3));
            await tasks.AddAsync(prerequisite);
            await tasks.AddAsync(task);
            Assert.True(await tasks.AddDependencyAsync(first.Id, task.Id, prerequisite.Id));

            var knowledge = KnowledgeEntry.Create(first.Id, "Setup", "Run tests", T0.AddMinutes(4));
            await new SqliteKnowledgeEntryStore(database.Factory).AddAsync(knowledge);
            var decision = TechnicalDecision.Create(
                first.Id, "Storage", "Offline", "Use SQLite", now: T0.AddMinutes(5));
            await new SqliteTechnicalDecisionStore(database.Factory).AddAsync(decision);
            var evidence = EvidenceReference.Create(
                first.Id,
                EvidenceKind.TestRun,
                "Test run",
                "https://example.com/run/1",
                task.Id,
                T0.AddMinutes(6));
            await new SqliteEvidenceStore(database.Factory).AddAsync(evidence);

            var taskStore = new TaskAggregateStore(database.Factory);
            var current = await taskStore.LoadAsync(first.Id, task.Id);
            var stale = await taskStore.LoadAsync(first.Id, task.Id);
            Assert.NotNull(current);
            Assert.NotNull(stale);
            current.Aggregate.ChangeStatus(ProjectBrain.Domain.Planning.TaskStatus.InProgress, now: T0.AddMinutes(7));
            await taskStore.SaveAsync(current.Aggregate, current.Revision);
            stale.Aggregate.UpdateDetails(
                "Stale",
                "Must not persist",
                TaskPriority.Medium,
                dueAtUtc: null,
                now: T0.AddMinutes(8));
            await Assert.ThrowsAsync<ProjectBrain.Application.Planning.TaskConcurrencyException>(
                () => taskStore.SaveAsync(stale.Aggregate, stale.Revision));

            var restarted = new SqliteActivityEventStore(new ProjectBrainContextFactory(database.Path));
            var firstEvents = await restarted.ListAsync(first.Id);
            Assert.Equal(9, firstEvents.Count);
            Assert.All(firstEvents, item => Assert.Equal(first.Id, item.ProjectId));
            Assert.Single(await restarted.ListAsync(second.Id));

            var taskEvents = await restarted.ListAsync(
                first.Id,
                new ActivityEventFilter(EntityType: ActivityEntityType.Task));
            Assert.Equal(3, taskEvents.Count);
            Assert.Equal(2, taskEvents.Count(item => item.RelatedEntityId == task.Id));
            Assert.Single(await restarted.ListAsync(
                first.Id,
                new ActivityEventFilter(
                    Kind: ActivityKind.Updated,
                    EntityType: ActivityEntityType.Task,
                    Search: "updated")));
            Assert.Empty(await restarted.ListAsync(
                second.Id,
                new ActivityEventFilter(EntityType: ActivityEntityType.Evidence)));
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task Timeline_ValidatesFiltersAndDatabaseConstraints()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var project = SoftwareProject.Create("Validation", now: T0);
            await new SqliteProjectRepository(database.Factory).AddAsync(project);
            var store = new SqliteActivityEventStore(database.Factory);

            await Assert.ThrowsAsync<ArgumentException>(() => store.ListAsync(Guid.Empty));
            await Assert.ThrowsAsync<ArgumentException>(() => store.ListAsync(
                project.Id,
                new ActivityEventFilter(FromUtc: T0.AddDays(1), ToUtc: T0)));
            await Assert.ThrowsAsync<ArgumentException>(() => store.ListAsync(
                project.Id,
                new ActivityEventFilter(Search: new string('x', 121))));

            await using var db = database.Factory.CreateDbContext();
            db.ActivityEvents.Add(new ActivityEventRow
            {
                Id = Guid.NewGuid(),
                ProjectId = project.Id,
                Kind = 99,
                EntityType = (int)ActivityEntityType.Project,
                RelatedEntityId = project.Id,
                Origin = (int)ActivityOrigin.UserAction,
                Summary = "Invalid kind",
                OccurredAtUtcTicks = T0.UtcTicks
            });
            await Assert.ThrowsAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(
                () => db.SaveChangesAsync());
        }
        finally
        {
            database.Dispose();
        }
    }

    private sealed class TestDatabase : IDisposable
    {
        private TestDatabase(string root, string path)
        {
            Root = root;
            Path = path;
            Factory = new ProjectBrainContextFactory(path);
        }

        public string Root { get; }
        public string Path { get; }
        public ProjectBrainContextFactory Factory { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var root = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "projectbrain-timeline-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var path = System.IO.Path.Combine(root, "app.db");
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
