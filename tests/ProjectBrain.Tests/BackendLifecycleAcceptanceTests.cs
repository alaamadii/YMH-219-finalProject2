using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Dashboard;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Onboarding;
using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Onboarding;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Tests;

public sealed class BackendLifecycleAcceptanceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task TwoProjectJourney_SurvivesExportImportRestartAndBackupRestore()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-journey-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var databasePath = Path.Combine(root, "projectbrain.db");
        var packagePath = Path.Combine(root, "project.json");
        var backupPath = Path.Combine(root, "projectbrain.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var factory = new ProjectBrainContextFactory(databasePath);
            var time = new FixedTimeProvider(T0);
            var projects = new ProjectWorkspaceService(
                new SqliteProjectRepository(factory), new ProjectAggregateStore(factory), time);
            var planning = Planning(factory, time);
            var knowledge = Knowledge(factory, time);
            var phases = new ProjectDevelopmentPhaseService(new SqliteProjectDevelopmentPhaseStore(factory), time);
            var dashboard = Dashboard(factory);

            var first = await projects.CreateAsync("Alpha", "Offline planning workspace");
            var second = await projects.CreateAsync("Beta", "Independent workspace");
            var firstMilestone = await planning.CreateMilestoneAsync(first.Id, "Alpha MVP");
            var secondMilestone = await planning.CreateMilestoneAsync(second.Id, "Beta MVP");
            var foundation = await planning.CreateTaskAsync(
                first.Id, "Build foundation", priority: TaskPriority.High, milestoneId: firstMilestone.Id);
            var feature = await planning.CreateTaskAsync(
                first.Id, "Implement feature", priority: TaskPriority.Critical, milestoneId: firstMilestone.Id);
            var betaTask = await planning.CreateTaskAsync(
                second.Id, "Beta task", priority: TaskPriority.Low, milestoneId: secondMilestone.Id);
            Assert.True(await planning.AddDependencyAsync(first.Id, feature.Id, foundation.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                planning.AddDependencyAsync(first.Id, foundation.Id, feature.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                planning.AddDependencyAsync(first.Id, feature.Id, betaTask.Id));

            var firstPhase = await phases.GetAsync(first.Id);
            firstPhase = await phases.ChangeAsync(first.Id, firstPhase.Revision, ProjectDevelopmentPhase.Requirements);
            firstPhase = await phases.ChangeAsync(first.Id, firstPhase.Revision, ProjectDevelopmentPhase.Design);
            Assert.Equal(ProjectDevelopmentPhase.Design, firstPhase.Phase);
            Assert.Equal(ProjectDevelopmentPhase.Unknown, (await phases.GetAsync(second.Id)).Phase);

            var note = await knowledge.CreateKnowledgeAsync(first.Id, "Architecture", "Keep projects isolated in SQLite.");
            await knowledge.ReplaceKnowledgeTagsAsync(first.Id, note.Id, ["architecture"]);
            var decision = await knowledge.CreateDecisionAsync(
                first.Id, "Local storage", "Offline use", "SQLite persists structured records.");
            decision = await knowledge.ChangeDecisionStatusAsync(
                first.Id, decision.Id, decision.Revision, DecisionStatus.Accepted);
            var evidence = await knowledge.AddEvidenceAsync(
                first.Id, EvidenceKind.Document, "Test report", "https://example.com/test-report", foundation.Id);
            Assert.Equal(foundation.Id, evidence.TaskId);

            foundation = await planning.ChangeTaskStatusAsync(
                first.Id, foundation.Id, foundation.Revision, PlanningTaskStatus.InProgress);
            foundation = await planning.ChangeTaskStatusAsync(
                first.Id, foundation.Id, foundation.Revision, PlanningTaskStatus.Completed);
            var completedDashboard = await dashboard.GetAsync(first.Id);
            Assert.Equal(1, completedDashboard.Progress!.Completed);
            Assert.Equal(0, completedDashboard.Progress.Verified);
            Assert.Contains(completedDashboard.NextActions, action => action.TaskId == feature.Id);
            foundation = await planning.ChangeTaskStatusAsync(
                first.Id, foundation.Id, foundation.Revision, PlanningTaskStatus.Verified);
            var verifiedDashboard = await dashboard.GetAsync(first.Id);
            Assert.Equal(0, verifiedDashboard.Progress!.Completed);
            Assert.Equal(1, verifiedDashboard.Progress.Verified);
            Assert.Equal(ProjectDevelopmentPhase.Design, verifiedDashboard.DevelopmentPhase);
            Assert.Equal(
                verifiedDashboard.NextActions,
                NextActionPlanner.Plan(first.Id, await planning.ListTasksAsync(first.Id),
                    await planning.ListDependenciesAsync(first.Id), 5));
            Assert.DoesNotContain(verifiedDashboard.NextActions, action => action.TaskId == betaTask.Id);

            var prompt = OfflinePromptGenerator.Generate(new PromptDraftRequest(
                first.Id, first.Name, first.Description, PromptType.Feature,
                [await planning.GetTaskAsync(first.Id, feature.Id)],
                [new PromptContextItem("Knowledge", note.Title, note.Content)]));
            Assert.Contains("Implement feature", prompt.Content, StringComparison.Ordinal);
            Assert.DoesNotContain("Beta task", prompt.Content, StringComparison.Ordinal);

            var sourceProject = (await new ProjectAggregateStore(factory).LoadAsync(first.Id))!.Aggregate;
            var sourceMilestone = (await new SqliteMilestoneStore(factory).LoadAsync(first.Id, firstMilestone.Id))!.Aggregate;
            var sourceTasks = await Task.WhenAll(new[] { foundation.Id, feature.Id }.Select(async id =>
                (await new TaskAggregateStore(factory).LoadAsync(first.Id, id))!.Aggregate));
            var sourceKnowledge = (await new SqliteKnowledgeEntryStore(factory).LoadAsync(first.Id, note.Id))!.Aggregate;
            var sourceDecision = (await new SqliteTechnicalDecisionStore(factory).LoadAsync(first.Id, decision.Id))!.Aggregate;
            var sourcePhase = (await new SqliteProjectDevelopmentPhaseStore(factory).LoadAsync(first.Id))!.Aggregate;
            var preview = OnboardingPackageBuilder.Build(
                sourceProject, [sourceMilestone], sourceTasks,
                await planning.ListDependenciesAsync(first.Id), [sourceKnowledge], [sourceDecision],
                await knowledge.ListEvidenceAsync(first.Id), T0.AddMinutes(1),
                [new OnboardingKnowledgeTag(note.Id, "architecture")], sourcePhase);
            Assert.False(preview.RequiresReview);
            var codec = new JsonOnboardingPackageCodec();
            await codec.WriteAsync(preview.Package, packagePath);
            var imported = await new SqliteOnboardingImportService(factory).ImportAsync(
                await codec.ReadAsync(packagePath));
            Assert.NotEqual(first.Id, imported.ImportedProjectId);
            Assert.Equal(2, imported.TaskCount);

            var reopenedFactory = new ProjectBrainContextFactory(databasePath);
            var reopenedPlanning = Planning(reopenedFactory, time);
            var reopenedKnowledge = Knowledge(reopenedFactory, time);
            Assert.Equal(ProjectDevelopmentPhase.Design,
                (await new ProjectDevelopmentPhaseService(
                    new SqliteProjectDevelopmentPhaseStore(reopenedFactory), time).GetAsync(first.Id)).Phase);
            Assert.Equal(2, (await reopenedPlanning.ListTasksAsync(first.Id)).Count);
            Assert.Single(await reopenedPlanning.ListDependenciesAsync(first.Id));
            Assert.Single(await reopenedKnowledge.SearchKnowledgeByTagAsync(first.Id, "architecture"));
            Assert.Empty(await reopenedKnowledge.SearchKnowledgeAsync(second.Id, "Architecture"));
            await Assert.ThrowsAsync<PlanningItemNotFoundException>(() =>
                reopenedPlanning.GetTaskAsync(second.Id, feature.Id));
            Assert.Single(await reopenedPlanning.ListTasksAsync(second.Id));
            Assert.Equal(ProjectDevelopmentPhase.Design,
                (await Dashboard(reopenedFactory).GetAsync(imported.ImportedProjectId)).DevelopmentPhase);

            var recovery = new LocalDatabaseRecoveryService(databasePath, time);
            await recovery.CreateBackupAsync(backupPath);
            await projects.CreateAsync("After snapshot");
            Assert.Equal(4, (await projects.SearchAsync(null)).Count);
            await recovery.RestoreAsync(backupPath);
            var restoredProjects = await new ProjectWorkspaceService(
                new SqliteProjectRepository(new ProjectBrainContextFactory(databasePath)),
                new ProjectAggregateStore(new ProjectBrainContextFactory(databasePath)), time)
                .SearchAsync(null);
            Assert.Equal(3, restoredProjects.Count);
            Assert.DoesNotContain(restoredProjects, project => project.Name == "After snapshot");
            Assert.Contains(restoredProjects, project => project.Id == first.Id);
            Assert.Contains(restoredProjects, project => project.Id == second.Id);
            Assert.Contains(restoredProjects, project => project.Id == imported.ImportedProjectId);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }

    private static PlanningWorkspaceService Planning(ProjectBrainContextFactory factory, TimeProvider time) => new(
        new SqliteMilestoneStore(factory), new SqliteTaskStore(factory), new TaskAggregateStore(factory), time);

    private static KnowledgeWorkspaceService Knowledge(ProjectBrainContextFactory factory, TimeProvider time) => new(
        new SqliteKnowledgeEntryStore(factory), new SqliteTechnicalDecisionStore(factory),
        new SqliteEvidenceStore(factory), new SqliteKnowledgeTagStore(factory), time);

    private static ProjectDashboardService Dashboard(ProjectBrainContextFactory factory) => new(
        new SqliteProjectRepository(factory), new SqliteMilestoneStore(factory),
        new SqliteTaskStore(factory), new SqliteActivityEventStore(factory),
        new SqliteProjectDevelopmentPhaseStore(factory));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
