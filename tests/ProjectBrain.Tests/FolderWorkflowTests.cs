using System.Net;
using System.Text;
using System.Text.Json;
using ProjectBrain.Application.AI;
using ProjectBrain.Application.Folders;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Infrastructure.AI;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class FolderWorkflowTests
{
    [Fact]
    public async Task FolderScan_DraftAndReopen_UseScopedSourcesAndBoundedContext()
    {
        var root = Directory.CreateTempSubdirectory("brain-folder-");
        try
        {
            var project = root.CreateSubdirectory("inventory");
            var source = project.CreateSubdirectory("src");
            var ignored = project.CreateSubdirectory("node_modules");
            File.WriteAllText(Path.Combine(ignored.FullName, "tasks.md"), "- [ ] Ignore this");
            File.WriteAllText(Path.Combine(source.FullName, "Inventory.cs"), "class Inventory {}");
            File.WriteAllText(Path.Combine(project.FullName, "README.md"), "# Requirements\n- Track inventory\nPhase: implementation\n- [x] Set up\n- [ ] Test inventory counts");
            var folder = ProjectFolderScanner.Scan(project.FullName);
            Assert.Contains("implementation", folder.Phase, StringComparison.Ordinal);
            var task = Assert.Single(folder.NextSteps);
            Assert.Equal("README.md:5", task.Source);
            Assert.Equal("class Inventory {}", ProjectFolderScanner.ReadPreview(folder, "src/Inventory.cs"));
            Assert.Throws<ArgumentException>(() => ProjectFolderScanner.ReadPreview(folder, "../elsewhere"));
            var draft = CodexTaskPrompt.Generate("Inventory", PromptType.Tests, task.Text, "", folder,
                [new PromptContextItem("Note", "Last session", new string('X', 12000))]);
            Assert.Contains(task.Source, draft.Content, StringComparison.Ordinal);
            Assert.Contains("src/Inventory.cs", draft.Content, StringComparison.Ordinal);
            Assert.True(draft.Content.Length < 2000);
            var id = Guid.NewGuid();
            await new FolderBindingStore(root.FullName).ResolveAsync(project.FullName, _ => Task.FromResult(id));
            Assert.Equal(id, new FolderBindingStore(root.FullName).FindProject(project.FullName));
            Assert.Null(new FolderBindingStore(root.FullName).GetFolder(Guid.NewGuid()));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public async Task Ollama_RequiresReviewedContext_AndSendsOnlyTheDraftToLoopback()
    {
        using var handler = new LocalHandler();
        using var client = new HttpClient(handler);
        var enhancer = new OllamaPromptEnhancer(client);
        var request = new AiPromptEnhancementRequest(new PromptDraft("Test inventory counts", []), OllamaPromptEnhancer.DefaultModel, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => enhancer.EnhanceAsync(request));
        Assert.Equal(0, handler.Calls);
        var result = await enhancer.EnhanceAsync(request with { ContextApproved = true });
        Assert.Equal("Refined prompt", result.Content);
        Assert.Equal(1, handler.Calls);
    }

    private sealed class LocalHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal("http://127.0.0.1:11434/api/chat", request.RequestUri!.AbsoluteUri);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Equal("Test inventory counts", body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"message":{"content":"Refined prompt"}}""", Encoding.UTF8, "application/json")
            };
        }
    }
}
