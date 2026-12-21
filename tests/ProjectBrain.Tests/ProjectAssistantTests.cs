using ProjectBrain.Application.AI;
using ProjectBrain.Application.Dashboard;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.AI;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectAssistantTests
{
    [Fact]
    public async Task ContextAndConfirmedMemoriesStayWithinTheSelectedProject()
    {
        using var db = await WorkspaceApplicationServiceTests.TestDatabase.CreateAsync();
        var factory = db.Factory;
        var projects = new SqliteProjectRepository(factory);
        var milestones = new SqliteMilestoneStore(factory);
        var tasks = new SqliteTaskStore(factory);
        var dashboard = new ProjectDashboardService(projects, milestones, tasks, new SqliteActivityEventStore(factory),
            new SqliteProjectDevelopmentPhaseStore(factory));
        var knowledge = new KnowledgeWorkspaceService(new SqliteKnowledgeEntryStore(factory),
            new SqliteTechnicalDecisionStore(factory), new SqliteEvidenceStore(factory), new SqliteKnowledgeTagStore(factory));
        var planning = new PlanningWorkspaceService(milestones, tasks, new TaskAggregateStore(factory));
        var assistant = new ProjectAssistant(new ProjectAnalyzer(dashboard, projects, knowledge), knowledge);
        var project = SoftwareProject.Create("Orchid");
        var other = SoftwareProject.Create("Foreign");
        await projects.AddAsync(project);
        await projects.AddAsync(other);
        var id = project.Id;
        var task = await planning.CreateTaskAsync(id, "Publish demo");
        await planning.MoveTaskAsync(id, task.Id, task.Revision, BoardColumn.Blocked, "Waiting for BLUE-42");
        var foreign = await planning.CreateTaskAsync(other.Id, "Private work");
        var context = await assistant.ContextAsync(id, "demo", new(), task.Id);
        Assert.Contains("Orchid", context);
        Assert.Contains("BLUE-42", context);
        Assert.Contains("1 blocked", context);
        Assert.DoesNotContain("Private work", context);
        Assert.True(context.Length <= ProjectAssistant.ContextLimit);
        Assert.DoesNotContain("BLUE-42", await assistant.ContextAsync(id, "demo", new(false, false, false, false)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => assistant.ContextAsync(id, "demo", new(), foreign.Id));
        foreach (var target in Enum.GetValues<PromptDestination>())
        {
            var prompt = ProjectAssistant.Prompt(target, "Check demo", context, "password=private123");
            Assert.Contains("Check demo", prompt);
            Assert.Contains("BLUE-42", prompt);
            Assert.DoesNotContain("private123", prompt);
        }
        var turn = new AssistantTurn(id, "Next?", "Review demo", "Mock", "Test");
        Assert.DoesNotContain("Review demo", ProjectAssistant.Question(other.Id, "Next?", "", [turn]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => assistant.SaveAsync(id, turn, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => assistant.SaveAsync(other.Id, turn, true));
        Assert.Empty(await knowledge.MemoriesAsync(id));
        await assistant.SaveAsync(id, turn, true);
        Assert.Contains("unverified", Assert.Single(await knowledge.MemoriesAsync(id)).Value.Content);
        Assert.Empty(await knowledge.MemoriesAsync(other.Id));
    }

    [Fact]
    public async Task ConsentCancellationAndProviderFailuresNeverProduceAnAnswer()
    {
        var handler = new OfflineHandler();
        using var client = new HttpClient(handler);
        var provider = new OllamaPromptEnhancer(client);
        Task<AssistantTurn> Send(bool approved, CancellationToken token = default) =>
            ProjectAssistant.AskAsync(Guid.NewGuid(), "Next?", "Project Orchid", provider, "qwen2.5:1.5b", approved, token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(false));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Send(true, new CancellationToken(true)));
        Assert.Equal(0, handler.Calls);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(true));
        await Assert.ThrowsAsync<TimeoutException>(() => Send(true));
        Assert.Equal(2, handler.Calls);
    }

    private sealed class OfflineHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => ++Calls == 1 ? throw new HttpRequestException("Offline") : throw new TaskCanceledException();
    }
}
