using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Tests;

public sealed class WorkspaceApplicationServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PlanningService_OrchestratesAssignmentsStatusReopenAndDependencies()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var projects = new SqliteProjectRepository(database.Factory);
            var first = SoftwareProject.Create("First", now: T0);
            var second = SoftwareProject.Create("Second", now: T0);
            await projects.AddAsync(first);
            await projects.AddAsync(second);
            var service = new PlanningWorkspaceService(
                new SqliteMilestoneStore(database.Factory),
                new SqliteTaskStore(database.Factory),
                new TaskAggregateStore(database.Factory),
                new FixedTimeProvider(T0));

            var milestone = await service.CreateMilestoneAsync(first.Id, "MVP", "Ship", T0.AddDays(1));
            var task = await service.CreateTaskAsync(
                first.Id,
                "Feature",
                "Implement it",
                TaskPriority.High,
                T0.AddDays(1),
                milestone.Id);
            Assert.Equal(milestone.Id, task.MilestoneId);
            Assert.Equal(1, task.Revision);

            task = await service.ChangeTaskStatusAsync(
                first.Id, task.Id, task.Revision, PlanningTaskStatus.Blocked, "Waiting for input");
            Assert.Equal(PlanningTaskStatus.Blocked, task.Status);
            Assert.Equal("Waiting for input", task.BlockReason);
            task = await service.ResolveBlockerAsync(first.Id, task.Id, task.Revision);
            task = await service.ChangeTaskStatusAsync(
                first.Id, task.Id, task.Revision, PlanningTaskStatus.Completed);
            task = await service.ChangeTaskStatusAsync(
                first.Id, task.Id, task.Revision, PlanningTaskStatus.Verified);
            task = await service.ReopenTaskAsync(first.Id, task.Id, task.Revision);
            Assert.Equal(PlanningTaskStatus.InProgress, task.Status);
            Assert.Null(task.BlockReason);
            Assert.Equal(6, task.Revision);

            var prerequisite = await service.CreateTaskAsync(first.Id, "Foundation");
            Assert.True(await service.AddDependencyAsync(first.Id, task.Id, prerequisite.Id));
            Assert.False(await service.AddDependencyAsync(first.Id, task.Id, prerequisite.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.AddDependencyAsync(first.Id, prerequisite.Id, task.Id));
            Assert.True(await service.RemoveDependencyAsync(first.Id, task.Id, prerequisite.Id));
            Assert.False(await service.RemoveDependencyAsync(first.Id, task.Id, prerequisite.Id));

            var foreignMilestone = await service.CreateMilestoneAsync(second.Id, "Foreign");
            await Assert.ThrowsAsync<PlanningItemNotFoundException>(() => service.AssignMilestoneAsync(
                first.Id, task.Id, task.Revision, foreignMilestone.Id));
            await Assert.ThrowsAsync<TaskConcurrencyException>(() => service.UpdateTaskAsync(
                first.Id,
                task.Id,
                1,
                "Stale",
                null,
                TaskPriority.Low,
                null));
        }
        finally
        {
            database.Dispose();
        }
    }

    [Fact]
    public async Task KnowledgeService_SearchesProjectScopeAndEnforcesRevisionsAndDecisionRules()
    {
        var database = await TestDatabase.CreateAsync();
        try
        {
            var projects = new SqliteProjectRepository(database.Factory);
            var first = SoftwareProject.Create("First", now: T0);
            var second = SoftwareProject.Create("Second", now: T0);
            await projects.AddAsync(first);
            await projects.AddAsync(second);
            var service = new KnowledgeWorkspaceService(
                new SqliteKnowledgeEntryStore(database.Factory),
                new SqliteTechnicalDecisionStore(database.Factory),
                new SqliteEvidenceStore(database.Factory),
                new SqliteKnowledgeTagStore(database.Factory),
                new FixedTimeProvider(T0));

            var knowledge = await service.CreateKnowledgeAsync(
                first.Id, "Local setup", "Restore, build, and run tests.");
            Assert.Single(await service.SearchKnowledgeAsync(first.Id, "build"));
            Assert.Empty(await service.SearchKnowledgeAsync(second.Id, "build"));
            knowledge = await service.UpdateKnowledgeAsync(
                first.Id, knowledge.Id, knowledge.Revision, "Local setup", "Build in Release mode.");
            Assert.Equal(2, knowledge.Revision);
            var tags = await service.ReplaceKnowledgeTagsAsync(
                first.Id, knowledge.Id, ["Architecture", "dotnet-10"]);
            Assert.Equal(["architecture", "dotnet-10"], tags.Select(item => item.Name));
            Assert.Equal(2, (await service.GetKnowledgeTagsAsync(first.Id, knowledge.Id)).Count);
            Assert.Single(await service.SearchKnowledgeByTagAsync(first.Id, "ARCHITECTURE"));
            Assert.Empty(await service.SearchKnowledgeByTagAsync(second.Id, "architecture"));
            await Assert.ThrowsAsync<ArgumentException>(() => service.ReplaceKnowledgeTagsAsync(
                first.Id, knowledge.Id, ["duplicate", "DUPLICATE"]));
            await Assert.ThrowsAsync<KnowledgeEntryConcurrencyException>(() =>
                service.UpdateKnowledgeAsync(first.Id, knowledge.Id, 1, "Stale", "Stale"));

            var decision = await service.CreateDecisionAsync(
                first.Id,
                "Storage",
                "The product must work offline.",
                "SQLite provides local transactions.",
                "JSON files",
                "A local database file must be backed up.");
            Assert.Single(await service.SearchDecisionsAsync(first.Id, "transactions"));
            Assert.Empty(await service.SearchDecisionsAsync(second.Id, "transactions"));
            decision = await service.ChangeDecisionStatusAsync(
                first.Id, decision.Id, decision.Revision, DecisionStatus.Accepted);
            Assert.Equal(DecisionStatus.Accepted, decision.Status);

            var evidence = await service.AddEvidenceAsync(
                first.Id,
                EvidenceKind.Document,
                "Architecture",
                "https://example.com/architecture");
            Assert.Equal(first.Id, evidence.ProjectId);
            Assert.Single(await service.ListEvidenceAsync(first.Id));
            Assert.Empty(await service.ListEvidenceAsync(second.Id));

            await Assert.ThrowsAsync<ArgumentException>(() =>
                service.SearchKnowledgeAsync(first.Id, new string('x', 121)));
            await Assert.ThrowsAsync<KnowledgeItemNotFoundException>(() =>
                service.GetDecisionAsync(first.Id, Guid.NewGuid()));
        }
        finally
        {
            database.Dispose();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    internal sealed class TestDatabase : IDisposable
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
                "projectbrain-workspace-services-" + Guid.NewGuid().ToString("N"));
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
