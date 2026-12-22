using ProjectBrain.Application.Dashboard;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectAnalyzerTests
{
    [Theory]
    [InlineData(0, RiskLevel.Critical)]
    [InlineData(39, RiskLevel.Critical)]
    [InlineData(40, RiskLevel.High)]
    [InlineData(59, RiskLevel.High)]
    [InlineData(60, RiskLevel.Medium)]
    [InlineData(79, RiskLevel.Medium)]
    [InlineData(80, RiskLevel.Low)]
    [InlineData(100, RiskLevel.Low)]
    public void RiskThresholds(int score, RiskLevel expected) => Assert.Equal(expected, ProjectAnalyzer.RiskFor(score));

    [Fact]
    public async Task OfflineAnalysisExcludesArchivedWorkAndRanksOnlyEligibleTasks()
    {
        using var db = await WorkspaceApplicationServiceTests.TestDatabase.CreateAsync();
        var factory = db.Factory;
        var projects = new SqliteProjectRepository(factory);
        var milestones = new SqliteMilestoneStore(factory);
        var tasks = new SqliteTaskStore(factory);
        var activity = new SqliteActivityEventStore(factory);
        var dashboard = new ProjectDashboardService(projects, milestones, tasks, activity,
            new SqliteProjectDevelopmentPhaseStore(factory));
        var knowledge = new KnowledgeWorkspaceService(new SqliteKnowledgeEntryStore(factory),
            new SqliteTechnicalDecisionStore(factory), new SqliteEvidenceStore(factory), new SqliteKnowledgeTagStore(factory));
        var planning = new PlanningWorkspaceService(milestones, tasks, new TaskAggregateStore(factory));
        var today = new DateTimeOffset(DateTime.Today.AddHours(12));
        var analyzer = new ProjectAnalyzer(dashboard, projects, knowledge, new Clock(today));
        var project = SoftwareProject.Create("Local");
        var empty = SoftwareProject.Create("Other");
        await projects.AddAsync(project);
        await projects.AddAsync(empty);
        var id = project.Id;
        var release = await planning.CreateMilestoneAsync(id, "Release", "", today.AddDays(-1));
        var first = await planning.CreateTaskAsync(id, "Prerequisite", "", TaskPriority.High, today.AddDays(-1),
            release.Id, new TaskPlan(EstimatedHours: 3.5m));
        var waiting = await planning.CreateTaskAsync(id, "Waiting", "", TaskPriority.Critical, today, release.Id);
        await planning.AddDependencyAsync(id, waiting.Id, first.Id);
        var blocked = await planning.CreateTaskAsync(id, "Blocked");
        await planning.MoveTaskAsync(id, blocked.Id, blocked.Revision, BoardColumn.Blocked, "No access");
        var done = await planning.CreateTaskAsync(id, "Finished", dueAtUtc: today.AddDays(-3), milestoneId: release.Id,
            plan: new TaskPlan(EstimatedHours: 100));
        done = await planning.MoveTaskAsync(id, done.Id, done.Revision, BoardColumn.InProgress);
        await planning.MoveTaskAsync(id, done.Id, done.Revision, BoardColumn.Done);
        var removed = await planning.CreateTaskAsync(id, "Archived", dueAtUtc: today.AddDays(-2));
        var archive = new SqliteProjectContentArchiveStore(factory);
        await archive.SetArchivedAsync(id, ProjectContentType.Task, removed.Id, true, DateTimeOffset.UtcNow);
        var problem = await knowledge.SaveMemoryAsync(id, new("Outage", "Data unavailable",
            new(MemoryCategory.Problem, MemoryImportance.Critical)));
        var before = await dashboard.GetAsync(id);
        var result = (await analyzer.AnalyzeAsync(id)).Analysis;
        Assert.Equal(49, result.Health);
        Assert.Equal(RiskLevel.High, result.Risk);
        Assert.Equal(1, result.OverdueTasks);
        Assert.Equal(3.5m, result.KnownRemainingHours);
        Assert.Equal(2, result.MissingEstimates);
        Assert.Equal(25m, result.Dashboard.Progress!.CompletionPercent);
        Assert.Equal(33, Assert.Single(result.Milestones).Percent);
        Assert.Equal(problem, result.Actions[0].Id);
        Assert.Equal(first.Id, result.Actions[1].Id);
        Assert.Contains("Prerequisite for 1", result.Actions[1].Reason, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Actions, a => a.Id == waiting.Id || a.Id == removed.Id || a.Id == done.Id);
        Assert.Contains(result.Issues, i => i.Id == waiting.Id && i.Reason.Contains("0 days left", StringComparison.Ordinal));
        Assert.Equal(result.Actions.Count, result.Actions.Select(a => a.Id).Distinct().Count());
        Assert.Equal(before.RecentActivity.Select(e => e.Id), (await dashboard.GetAsync(id)).RecentActivity.Select(e => e.Id));
        var other = (await analyzer.AnalyzeAsync(empty.Id)).Analysis;
        Assert.Null(other.Health);
        Assert.Null(other.Dashboard.Progress!.CompletionPercent);
        Assert.Empty(other.Actions);
        Assert.Empty(other.Issues);
        var later = new ProjectAnalyzer(dashboard, projects, knowledge, new Clock(today.AddDays(14)));
        Assert.Contains((await later.AnalyzeAsync(id)).Analysis.Issues, i => i.Target == AnalysisTarget.Project);
        await archive.SetArchivedAsync(id, ProjectContentType.Knowledge, problem, true, DateTimeOffset.UtcNow);
        Assert.Equal(0, (await analyzer.AnalyzeAsync(id)).Analysis.OpenProblems);

        // Ensure planning rows past the normal dashboard limit participate in the result.
        await using (var context = factory.CreateDbContext())
        {
            for (var i = 0; i < 201; i++)
                context.Tasks.Add(new TaskRow
                {
                    Id = Guid.NewGuid(),
                    ProjectId = empty.Id,
                    Title = $"Work {i}",
                    Status = (int)ProjectBrain.Domain.Planning.TaskStatus.Blocked,
                    BlockReason = "Review",
                    DueAtUtc = today.AddDays(-1).ToUniversalTime(),
                    CreatedAtUtc = today.ToUniversalTime(),
                    UpdatedAtUtc = today.ToUniversalTime()
                });
            await context.SaveChangesAsync();
        }
        var large = (await analyzer.AnalyzeAsync(empty.Id)).Analysis;
        Assert.Equal(201, large.Dashboard.Progress!.Blocked);
        Assert.Equal(201, large.OverdueTasks);
        Assert.Equal(38, large.Health);
        for (var i = 0; i < 2; i++)
            await knowledge.SaveMemoryAsync(empty.Id, new($"Failure {i}", "Unavailable",
                new(MemoryCategory.Problem, MemoryImportance.Critical)));
        Assert.Equal(0, (await analyzer.AnalyzeAsync(empty.Id)).Analysis.Health);
        var workspace = new ProjectWorkspaceService(projects, new ProjectAggregateStore(factory));
        await workspace.ArchiveAsync(empty.Id, other.Dashboard.Project.Revision);
        var archived = (await analyzer.AnalyzeAsync(empty.Id)).Analysis;
        Assert.Null(archived.Health);
        Assert.Empty(archived.Actions);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
