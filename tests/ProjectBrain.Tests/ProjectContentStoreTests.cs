using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectContentStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rehydrate_ProjectContentPreservesIdentityAndRejectsInvalidState()
    {
        var projectId = Guid.NewGuid();
        var milestoneId = Guid.NewGuid();
        var milestone = Milestone.Rehydrate(
            milestoneId,
            projectId,
            "Release",
            "Ship it",
            MilestoneStatus.InProgress,
            T0.AddDays(1),
            T0,
            T0.AddMinutes(1));
        Assert.Equal(milestoneId, milestone.Id);
        Assert.Equal(MilestoneStatus.InProgress, milestone.Status);

        var knowledgeId = Guid.NewGuid();
        var knowledge = KnowledgeEntry.Rehydrate(
            knowledgeId,
            projectId,
            "Setup",
            "Use the documented SDK.",
            T0,
            T0.AddMinutes(1));
        Assert.Equal(knowledgeId, knowledge.Id);

        var decisionId = Guid.NewGuid();
        var decision = TechnicalDecision.Rehydrate(
            decisionId,
            projectId,
            "Storage",
            "Local workspace",
            "Offline use",
            "Cloud",
            "Single machine",
            DecisionStatus.Accepted,
            T0,
            T0.AddMinutes(1));
        Assert.Equal(decisionId, decision.Id);
        Assert.Equal(DecisionStatus.Accepted, decision.Status);

        var evidenceId = Guid.NewGuid();
        var evidence = EvidenceReference.Rehydrate(
            evidenceId,
            projectId,
            EvidenceKind.Document,
            "Design",
            "https://example.com/design",
            null,
            T0);
        Assert.Equal(evidenceId, evidence.Id);

        Assert.Throws<ArgumentException>(() => Milestone.Rehydrate(
            Guid.Empty, projectId, "Release", null, MilestoneStatus.Planned, null, T0, T0));
        Assert.Throws<ArgumentException>(() => KnowledgeEntry.Rehydrate(
            Guid.NewGuid(), projectId, "Setup", "Content", T0.AddMinutes(1), T0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TechnicalDecision.Rehydrate(
            Guid.NewGuid(), projectId, "Decision", "Context", "Rationale", null, null,
            (DecisionStatus)999, T0, T0));
        Assert.Throws<ArgumentException>(() => EvidenceReference.Rehydrate(
            Guid.NewGuid(), projectId, EvidenceKind.Document, "Unsafe", "file:///private.txt", null, T0));
    }

    [Fact]
    public async Task MilestoneStore_RoundTripsAndRejectsStaleOrArchivedWrites()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var project = SoftwareProject.Create("Milestones", now: T0);
            await new SqliteProjectRepository(database.Factory).AddAsync(project);
            var store = new SqliteMilestoneStore(database.Factory);
            var milestone = Milestone.Create(project.Id, "MVP", "First release", now: T0);
            await store.AddAsync(milestone);

            var current = await store.LoadAsync(project.Id, milestone.Id);
            var stale = await store.LoadAsync(project.Id, milestone.Id);
            Assert.NotNull(current);
            Assert.NotNull(stale);
            current.Aggregate.UpdateDetails("MVP ready", "First release", T0.AddDays(1), T0);
            Assert.Equal(2, await store.SaveAsync(current.Aggregate, current.Revision));

            stale.Aggregate.ChangeStatus(MilestoneStatus.InProgress, T0);
            await Assert.ThrowsAsync<MilestoneConcurrencyException>(
                () => store.SaveAsync(stale.Aggregate, stale.Revision));

            var persisted = await store.LoadAsync(project.Id, milestone.Id);
            Assert.NotNull(persisted);
            Assert.Equal("MVP ready", persisted.Aggregate.Title);
            Assert.Equal(2, persisted.Revision);
            Assert.Single(await store.ListAsync(project.Id));

            await database.ArchiveAsync(project.Id);
            persisted.Aggregate.ChangeStatus(MilestoneStatus.Completed, T0.AddMinutes(1));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => store.SaveAsync(persisted.Aggregate, persisted.Revision));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => store.AddAsync(Milestone.Create(project.Id, "Blocked", now: T0)));
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task KnowledgeAndDecisionStores_RoundTripWithRevisionConflicts()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var project = SoftwareProject.Create("Knowledge", now: T0);
            await new SqliteProjectRepository(database.Factory).AddAsync(project);

            var knowledgeStore = new SqliteKnowledgeEntryStore(database.Factory);
            var entry = KnowledgeEntry.Create(project.Id, "Architecture", "Layered", T0);
            await knowledgeStore.AddAsync(entry);
            var firstEntry = await knowledgeStore.LoadAsync(project.Id, entry.Id);
            var staleEntry = await knowledgeStore.LoadAsync(project.Id, entry.Id);
            Assert.NotNull(firstEntry);
            Assert.NotNull(staleEntry);
            firstEntry.Aggregate.Update("Architecture", "Local-first layered architecture", T0);
            Assert.Equal(2, await knowledgeStore.SaveAsync(firstEntry.Aggregate, firstEntry.Revision));
            staleEntry.Aggregate.Update("Stale", "Must not win", T0);
            await Assert.ThrowsAsync<KnowledgeEntryConcurrencyException>(
                () => knowledgeStore.SaveAsync(staleEntry.Aggregate, staleEntry.Revision));

            var decisionStore = new SqliteTechnicalDecisionStore(database.Factory);
            var decision = TechnicalDecision.Create(
                project.Id,
                "Database",
                "Offline desktop",
                "SQLite is local and transactional",
                now: T0);
            await decisionStore.AddAsync(decision);
            var firstDecision = await decisionStore.LoadAsync(project.Id, decision.Id);
            var staleDecision = await decisionStore.LoadAsync(project.Id, decision.Id);
            Assert.NotNull(firstDecision);
            Assert.NotNull(staleDecision);
            firstDecision.Aggregate.ChangeStatus(DecisionStatus.Accepted, T0);
            Assert.Equal(2, await decisionStore.SaveAsync(firstDecision.Aggregate, firstDecision.Revision));
            staleDecision.Aggregate.UpdateDetails(
                "Database stale", "Context", "Rationale", null, null, T0);
            await Assert.ThrowsAsync<TechnicalDecisionConcurrencyException>(
                () => decisionStore.SaveAsync(staleDecision.Aggregate, staleDecision.Revision));

            Assert.Equal("Local-first layered architecture",
                (await knowledgeStore.LoadAsync(project.Id, entry.Id))!.Aggregate.Content);
            Assert.Equal(DecisionStatus.Accepted,
                (await decisionStore.LoadAsync(project.Id, decision.Id))!.Aggregate.Status);
            Assert.Single(await knowledgeStore.ListAsync(project.Id));
            Assert.Single(await decisionStore.ListAsync(project.Id));
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task EvidenceStore_EnforcesTaskOwnershipArchiveAndProjectIsolation()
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
            var firstTask = ProjectTask.Create(first.Id, "First task", now: T0);
            var secondTask = ProjectTask.Create(second.Id, "Second task", now: T0);
            await tasks.AddAsync(firstTask);
            await tasks.AddAsync(secondTask);

            var store = new SqliteEvidenceStore(database.Factory);
            var crossProject = EvidenceReference.Create(
                first.Id,
                EvidenceKind.TestRun,
                "Wrong task",
                "https://example.com/run/1",
                secondTask.Id,
                T0);
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.AddAsync(crossProject));

            var evidence = EvidenceReference.Create(
                first.Id,
                EvidenceKind.TestRun,
                "CI result",
                "https://example.com/run/2",
                firstTask.Id,
                T0);
            await store.AddAsync(evidence);
            var persisted = await store.GetAsync(first.Id, evidence.Id);
            Assert.NotNull(persisted);
            Assert.Equal(evidence.Id, persisted.Id);
            Assert.Equal(firstTask.Id, persisted.TaskId);
            Assert.Null(await store.GetAsync(second.Id, evidence.Id));
            Assert.Single(await store.ListAsync(first.Id));
            Assert.Empty(await store.ListAsync(second.Id));

            await database.ArchiveAsync(first.Id);
            var archivedEvidence = EvidenceReference.Create(
                first.Id,
                EvidenceKind.Document,
                "Archived",
                "https://example.com/document",
                now: T0);
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.AddAsync(archivedEvidence));
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task MutableContentRevisionConstraints_RejectNonPositiveValues()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var project = SoftwareProject.Create("Revision constraints", now: T0);
            await new SqliteProjectRepository(database.Factory).AddAsync(project);
            var milestone = Milestone.Create(project.Id, "Milestone", now: T0);
            var knowledge = KnowledgeEntry.Create(project.Id, "Knowledge", "Content", T0);
            var decision = TechnicalDecision.Create(
                project.Id, "Decision", "Context", "Rationale", now: T0);
            await new SqliteMilestoneStore(database.Factory).AddAsync(milestone);
            await new SqliteKnowledgeEntryStore(database.Factory).AddAsync(knowledge);
            await new SqliteTechnicalDecisionStore(database.Factory).AddAsync(decision);

            await using var db = database.Factory.CreateDbContext();
            await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlAsync(
                $"UPDATE milestones SET Revision = 0 WHERE Id = {milestone.Id}"));
            await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlAsync(
                $"UPDATE knowledge SET Revision = 0 WHERE Id = {knowledge.Id}"));
            await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlAsync(
                $"UPDATE decisions SET Revision = 0 WHERE Id = {decision.Id}"));
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task KnowledgeTags_EnforceOwnershipArchiveAndNormalizedDatabaseValues()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var first = SoftwareProject.Create("First", now: T0);
            var second = SoftwareProject.Create("Second", now: T0);
            var projects = new SqliteProjectRepository(database.Factory);
            await projects.AddAsync(first);
            await projects.AddAsync(second);
            var knowledge = KnowledgeEntry.Create(first.Id, "Setup", "Build", T0);
            await new SqliteKnowledgeEntryStore(database.Factory).AddAsync(knowledge);
            var tags = new SqliteKnowledgeTagStore(database.Factory);

            await tags.ReplaceAsync(
                first.Id, knowledge.Id, [new KnowledgeTag("architecture")], T0);
            Assert.Single(await tags.ListAsync(first.Id, knowledge.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(() => tags.ReplaceAsync(
                second.Id, knowledge.Id, [new KnowledgeTag("cross-project")], T0));

            await using (var db = database.Factory.CreateDbContext())
            {
                db.KnowledgeTags.Add(new KnowledgeTagRow
                {
                    ProjectId = first.Id,
                    KnowledgeId = knowledge.Id,
                    Name = "UPPERCASE"
                });
                await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            }

            await database.ArchiveAsync(first.Id);
            await Assert.ThrowsAsync<InvalidOperationException>(() => tags.ReplaceAsync(
                first.Id, knowledge.Id, [new KnowledgeTag("archived")], T0));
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

        public string Root { get; }
        public ProjectBrainContextFactory Factory { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var root = Path.Combine(Path.GetTempPath(), "projectbrain-content-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "app.db");
            await LocalDatabase.InitializeAsync(path);
            return new TestDatabase(root, new ProjectBrainContextFactory(path));
        }

        public async Task ArchiveAsync(Guid projectId)
        {
            await using var db = Factory.CreateDbContext();
            await db.Projects.Where(project => project.Id == projectId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    project => project.Lifecycle,
                    (int)ProjectLifecycle.Archived));
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(Root, true);
        }
    }
}
