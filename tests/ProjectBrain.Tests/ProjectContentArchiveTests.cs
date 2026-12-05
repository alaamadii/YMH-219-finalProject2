using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectContentArchiveTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ArchiveRestore_HidesActiveKnowledgePreservesTagsAndInvalidatesStaleWrites()
    {
        using var database = await TestDatabase.CreateAsync();
        var projects = new SqliteProjectRepository(database.Factory);
        var first = SoftwareProject.Create("First", now: T0);
        var second = SoftwareProject.Create("Second", now: T0);
        await projects.AddAsync(first);
        await projects.AddAsync(second);

        var knowledgeStore = new SqliteKnowledgeEntryStore(database.Factory);
        var knowledge = KnowledgeEntry.Create(first.Id, "Architecture", "Layered", T0);
        await knowledgeStore.AddAsync(knowledge);
        var stale = await knowledgeStore.LoadAsync(first.Id, knowledge.Id);
        Assert.NotNull(stale);
        var tags = new SqliteKnowledgeTagStore(database.Factory);
        await tags.ReplaceAsync(first.Id, knowledge.Id, [new KnowledgeTag("architecture")], T0);

        var archive = new SqliteProjectContentArchiveStore(database.Factory);
        Assert.True(await archive.SetArchivedAsync(
            first.Id, ProjectContentType.Knowledge, knowledge.Id, true, T0.AddMinutes(1)));
        Assert.False(await archive.SetArchivedAsync(
            first.Id, ProjectContentType.Knowledge, knowledge.Id, true, T0.AddMinutes(2)));
        Assert.Null(await knowledgeStore.LoadAsync(first.Id, knowledge.Id));
        Assert.Empty(await knowledgeStore.ListAsync(first.Id));
        Assert.Empty(await knowledgeStore.SearchAsync(first.Id, "Architecture"));
        Assert.Empty(await tags.ListAsync(first.Id, knowledge.Id));
        Assert.Empty(await tags.SearchEntryIdsAsync(first.Id, new KnowledgeTag("architecture")));

        var archived = Assert.Single(await archive.ListArchivedAsync(first.Id));
        Assert.Equal(ProjectContentType.Knowledge, archived.Type);
        Assert.Equal(knowledge.Id, archived.Id);
        Assert.Equal(T0.AddMinutes(1), archived.ArchivedAtUtc);
        Assert.Empty(await archive.ListArchivedAsync(second.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => archive.SetArchivedAsync(
            second.Id, ProjectContentType.Knowledge, knowledge.Id, true, T0.AddMinutes(2)));

        Assert.True(await archive.SetArchivedAsync(
            first.Id, ProjectContentType.Knowledge, knowledge.Id, false, T0.AddMinutes(3)));
        Assert.Single(await tags.ListAsync(first.Id, knowledge.Id));
        Assert.Single(await tags.SearchEntryIdsAsync(first.Id, new KnowledgeTag("architecture")));
        stale.Aggregate.Update("Stale", "Must not persist", T0.AddMinutes(4));
        await Assert.ThrowsAsync<KnowledgeEntryConcurrencyException>(() =>
            knowledgeStore.SaveAsync(stale.Aggregate, stale.Revision));

        var events = await new SqliteActivityEventStore(database.Factory).ListAsync(first.Id);
        Assert.Equal(2, events.Count(item => item.RelatedEntityId == knowledge.Id &&
            (item.Summary.Contains("archived", StringComparison.Ordinal) ||
             item.Summary.Contains("restored", StringComparison.Ordinal))));

        await database.ArchiveProjectAsync(first.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => archive.SetArchivedAsync(
            first.Id, ProjectContentType.Knowledge, knowledge.Id, true, T0.AddMinutes(5)));
    }

    [Fact]
    public async Task ArchiveRelationships_RequireActiveChildrenToBeArchivedFirst()
    {
        using var database = await TestDatabase.CreateAsync();
        var project = SoftwareProject.Create("Relationships", now: T0);
        await new SqliteProjectRepository(database.Factory).AddAsync(project);
        var milestones = new SqliteMilestoneStore(database.Factory);
        var milestone = Milestone.Create(project.Id, "Release", now: T0);
        await milestones.AddAsync(milestone);
        var tasks = new SqliteTaskStore(database.Factory);
        var prerequisite = ProjectTask.Create(project.Id, "Foundation", now: T0);
        var task = ProjectTask.Create(project.Id, "Feature", now: T0);
        task.AssignMilestone(milestone, T0);
        await tasks.AddAsync(prerequisite);
        await tasks.AddAsync(task);
        Assert.True(await tasks.AddDependencyAsync(project.Id, task.Id, prerequisite.Id));
        var evidence = EvidenceReference.Create(
            project.Id, EvidenceKind.TestRun, "Passing tests", "https://example.com/test/1", task.Id, T0);
        await new SqliteEvidenceStore(database.Factory).AddAsync(evidence);

        var archive = new SqliteProjectContentArchiveStore(database.Factory);
        await Assert.ThrowsAsync<InvalidOperationException>(() => archive.SetArchivedAsync(
            project.Id, ProjectContentType.Milestone, milestone.Id, true, T0.AddMinutes(1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => archive.SetArchivedAsync(
            project.Id, ProjectContentType.Task, task.Id, true, T0.AddMinutes(1)));

        Assert.True(await archive.SetArchivedAsync(
            project.Id, ProjectContentType.Evidence, evidence.Id, true, T0.AddMinutes(2)));
        Assert.True(await tasks.RemoveDependencyAsync(project.Id, task.Id, prerequisite.Id));
        Assert.True(await archive.SetArchivedAsync(
            project.Id, ProjectContentType.Task, task.Id, true, T0.AddMinutes(3)));
        Assert.DoesNotContain(await tasks.ListAsync(project.Id), item => item.Id == task.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            tasks.AddDependencyAsync(project.Id, prerequisite.Id, task.Id));
        Assert.True(await archive.SetArchivedAsync(
            project.Id, ProjectContentType.Milestone, milestone.Id, true, T0.AddMinutes(4)));
        Assert.Empty(await milestones.ListAsync(project.Id));

        Assert.True(await archive.SetArchivedAsync(
            project.Id, ProjectContentType.Milestone, milestone.Id, false, T0.AddMinutes(5)));
        Assert.True(await archive.SetArchivedAsync(
            project.Id, ProjectContentType.Task, task.Id, false, T0.AddMinutes(6)));
        Assert.True(await archive.SetArchivedAsync(
            project.Id, ProjectContentType.Evidence, evidence.Id, false, T0.AddMinutes(7)));
        Assert.Single(await milestones.ListAsync(project.Id));
        Assert.Equal(2, (await tasks.ListAsync(project.Id)).Count);
    }

    [Fact]
    public async Task ArchiveTimestampConstraint_RejectsNonPositiveValues()
    {
        using var database = await TestDatabase.CreateAsync();
        var project = SoftwareProject.Create("Constraints", now: T0);
        await new SqliteProjectRepository(database.Factory).AddAsync(project);
        var knowledge = KnowledgeEntry.Create(project.Id, "Entry", "Content", T0);
        await new SqliteKnowledgeEntryStore(database.Factory).AddAsync(knowledge);

        await using var db = database.Factory.CreateDbContext();
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE knowledge SET ArchivedAtUtcTicks = 0 WHERE Id = {knowledge.Id}"));
    }

    private sealed class TestDatabase : IDisposable
    {
        private TestDatabase(string root, ProjectBrainContextFactory factory)
        {
            Root = root;
            Factory = factory;
        }

        private string Root { get; }
        public ProjectBrainContextFactory Factory { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var root = Path.Combine(Path.GetTempPath(), "projectbrain-archive-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "app.db");
            await LocalDatabase.InitializeAsync(path);
            return new TestDatabase(root, new ProjectBrainContextFactory(path));
        }

        public async Task ArchiveProjectAsync(Guid projectId)
        {
            await using var db = Factory.CreateDbContext();
            await db.Projects.Where(item => item.Id == projectId).ExecuteUpdateAsync(setters =>
                setters.SetProperty(item => item.Lifecycle, (int)ProjectLifecycle.Archived));
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(Root, true);
        }
    }
}
