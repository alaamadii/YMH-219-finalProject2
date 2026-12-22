using System.Net;
using System.Text;
using System.Text.Json;
using ProjectBrain.Application.AI;
using ProjectBrain.Application.Folders;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.AI;
using Xunit;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Tests;

public sealed class ProjectIntelligenceTests
{
    [Fact]
    public void DeepScanner_ExtractsDoneCurrentBlockedNextTablesCodeTodosAndTechStack()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-scan-");
        try
        {
            var src = root.CreateSubdirectory("src");
            var tests = root.CreateSubdirectory("tests");
            File.WriteAllText(Path.Combine(src.FullName, "App.csproj"),
                "<Project><PropertyGroup><UseWindowsForms>true</UseWindowsForms></PropertyGroup><ItemGroup><PackageReference Include=\"DevExpress.Win\" Version=\"26.1.7\" /><PackageReference Include=\"Microsoft.EntityFrameworkCore.Sqlite\" Version=\"10.0.0\" /></ItemGroup></Project>");
            File.WriteAllText(Path.Combine(src.FullName, "Service.cs"),
                "// TODO: Add caching for dashboard queries\n// FIXME: Handle empty connection string gracefully\npublic class Service {}");
            File.WriteAllText(Path.Combine(tests.FullName, "ServiceTests.cs"), "public class ServiceTests {}");
            File.WriteAllText(Path.Combine(root.FullName, "PROGRESS.md"),
                """
                # Project Progress

                ## Completed
                - [x] Build SQLite persistence schema
                - Implemented authentication tokens

                ## Active
                - [~] Migrate views to DevExpress controls

                ## Blockers
                - Blocked: Waiting for staging certificate renewal

                ## Next
                - [ ] Write end-to-end backup restore guide

                | Milestone | Work | Status |
                | --- | --- | --- |
                | M1 | Core domain | Complete |
                | M2 | Smart analysis | In Progress |
                | M3 | Release installer | Pending |
                """);
            File.WriteAllText(Path.Combine(root.FullName, "DECISION_LOG.md"),
                "1. **Use SQLite local-first**: Keeps developer data offline without external DB setup.");
            var fonts = root.CreateSubdirectory("public").CreateSubdirectory("fonts");
            File.WriteAllText(Path.Combine(fonts.FullName, "LICENSES.md"),
                "# Licenses\nMust be distributed entirely under this font license.");

            var scan = ProjectFolderScanner.Scan(root.FullName);

            Assert.DoesNotContain(scan.Requirements, i => i.Source.Contains("LICENSES.md", StringComparison.OrdinalIgnoreCase));

            Assert.Contains(scan.CompletedItems, i => i.Text.Contains("Build SQLite persistence schema", StringComparison.Ordinal));
            Assert.Contains(scan.CompletedItems, i => i.Text.Contains("M1 — Core domain", StringComparison.Ordinal));
            Assert.Contains(scan.CurrentItems, i => i.Text.Contains("Migrate views to DevExpress controls", StringComparison.Ordinal));
            Assert.Contains(scan.CurrentItems, i => i.Text.Contains("M2 — Smart analysis", StringComparison.Ordinal));
            Assert.Contains(scan.BlockedItems, i => i.Text.Contains("Waiting for staging certificate renewal", StringComparison.Ordinal));
            Assert.Contains(scan.BlockedItems, i => i.Text.Contains("Handle empty connection string gracefully", StringComparison.Ordinal));
            Assert.Contains(scan.NextSteps, i => i.Text.Contains("Write end-to-end backup restore guide", StringComparison.Ordinal));
            Assert.Contains(scan.NextSteps, i => i.Text.Contains("M3 — Release installer", StringComparison.Ordinal));
            Assert.Contains(scan.CodeTodos, i => i.Text.Contains("Add caching for dashboard queries", StringComparison.Ordinal));
            Assert.Contains(scan.Decisions, i => i.Text.Contains("Use SQLite local-first", StringComparison.Ordinal));
            Assert.Contains("DevExpress WinForms", scan.TechStack);
            Assert.Contains("SQLite", scan.TechStack);
            Assert.Contains("Automated Tests", scan.TechStack);
            Assert.Equal(ProjectDevelopmentPhase.Implementation, scan.InferredPhase);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task OllamaProjectAnalyst_SynthesizesStructuredJsonRedactsSecretsAndDeduplicatesExistingTasks()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-ollama-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "README.md"),
                "# Demo App\nAPI_KEY=sk-proj-1234567890abcdef1234567890abcdef\n- [x] Setup database\n- [ ] Build export screen");
            var scan = ProjectFolderScanner.Scan(root.FullName);
            var existing = new[]
            {
                new TaskSnapshot(Guid.NewGuid(), Guid.NewGuid(), null, "Setup database", "", PlanningTaskStatus.Completed, TaskPriority.Medium, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, 1)
            };

            using var handler = new FakeOllamaHandler();
            using var client = new HttpClient(handler);
            var analyst = new OllamaProjectAnalyst(client);

            var models = await analyst.ListInstalledModelsAsync();
            Assert.Equal(["project-brain-analyst:latest", "qwen2.5-coder:1.5b", "qwen2.5:1.5b"], models);

            var report = await analyst.AnalyzeProjectAsync("Demo App", scan, existing);

            Assert.Equal("Ollama + Deep Scan", report.Provider);
            Assert.Equal("project-brain-analyst:latest", report.Model);
            Assert.Equal(ProjectDevelopmentPhase.Testing, report.RecommendedPhase);
            Assert.Contains("demo project", report.ProjectPurpose, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(report.Milestones, m => m.Title == "Core Reporting");
            Assert.Contains("redacted", report.AiNotice ?? "", StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("sk-proj-1234567890abcdef", handler.LastChatRequestBody, StringComparison.Ordinal);
            Assert.Equal("json", handler.LastFormatValue);

            var alreadyTracked = Assert.Single(report.Tasks, t => t.Title == "Setup database");
            Assert.True(alreadyTracked.AlreadyTracked);
            Assert.False(alreadyTracked.SelectedByDefault);

            var nextTask = Assert.Single(report.Tasks, t => t.Title == "Add PDF report exporter");
            Assert.Equal(IntelligenceTaskCategory.Next, nextTask.Category);
            Assert.Equal(TaskPriority.High, nextTask.Priority);
            Assert.Equal("Core Reporting", nextTask.MilestoneTitle);
            Assert.True(nextTask.SelectedByDefault);

            Assert.Contains(report.Tasks, t => t.Category == IntelligenceTaskCategory.Current && t.Title == "Wire DevExpress grid filters");
            Assert.Contains(report.Tasks, t => t.Category == IntelligenceTaskCategory.Blocked && t.Title == "Resolve WAL lock timeout");
            Assert.Contains(report.Decisions, d => d.Title == "Use local SQLite store");
            Assert.Contains("ProjectPdfReportExporter", nextTask.ImplementationHint ?? "", StringComparison.Ordinal);
            Assert.Contains(report.KnowledgeNotes, n => n.Title == "Reporting Architecture Overview");
            Assert.NotNull(report.TokenBudget);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void CodeOnlyProjectWithoutMarkdown_ExtractsPurposeMilestonesStubsTasksAndDecisions()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-codeonly-");
        try
        {
            var forms = root.CreateSubdirectory("Forms");
            var services = root.CreateSubdirectory("Services");
            File.WriteAllText(Path.Combine(root.FullName, "Hesap.csproj"),
                "<Project><PropertyGroup><UseWindowsForms>true</UseWindowsForms></PropertyGroup><ItemGroup><PackageReference Include=\"Microsoft.EntityFrameworkCore.Sqlite\" Version=\"10.0.0\" /></ItemGroup></Project>");
            File.WriteAllText(Path.Combine(forms.FullName, "MainForm.cs"),
                "public class MainForm { public void Export() => throw new NotImplementedException(); }");
            File.WriteAllText(Path.Combine(services.FullName, "LedgerService.cs"),
                "public class LedgerService { public decimal Balance() => 0m; }");

            var scan = ProjectFolderScanner.Scan(root.FullName);
            var report = OllamaProjectAnalyst.BuildDeterministicReport("Hesap", scan, []);

            Assert.NotEmpty(scan.Modules);
            Assert.Contains(scan.Modules, m => m.KeySymbols.Contains("LedgerService"));
            Assert.NotEmpty(scan.CodeStubs);
            Assert.False(string.IsNullOrWhiteSpace(report.ProjectPurpose));
            Assert.False(string.IsNullOrWhiteSpace(scan.SetupHint));
            Assert.NotEmpty(report.Milestones);
            Assert.Contains(report.Tasks, t => t.Category == IntelligenceTaskCategory.Completed);
            Assert.Contains(report.Tasks, t => t.Category == IntelligenceTaskCategory.Next && t.Title.Contains("MainForm.cs", StringComparison.Ordinal));
            Assert.Contains(report.Tasks, t => t.Category == IntelligenceTaskCategory.Next && t.Title.Contains("automated unit tests", StringComparison.OrdinalIgnoreCase));
            Assert.NotEmpty(report.Decisions);
            Assert.All(report.Decisions, d => Assert.True(d.AcceptOnSync));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void TypeScriptPrismaProject_TagsPrismaMigrationsAndNotEfCoreMigrations()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-prisma-");
        try
        {
            var prismaMig = root.CreateSubdirectory(Path.Combine("prisma", "migrations", "20260101_init"));
            File.WriteAllText(Path.Combine(root.FullName, "package.json"),
                "{\"name\":\"hesap\",\"description\":\"Business finance SaaS\",\"dependencies\":{\"next\":\"15.0.0\",\"react\":\"19.0.0\",\"@prisma/client\":\"6.0.0\"}}");
            File.WriteAllText(Path.Combine(root.FullName, "prisma", "schema.prisma"), "datasource db { provider = \"postgresql\" }");
            File.WriteAllText(Path.Combine(prismaMig.FullName, "migration.sql"), "CREATE TABLE accounts (id INT);");
            File.WriteAllText(Path.Combine(root.FullName, "index.ts"), "export const ready = true;");

            var scan = ProjectFolderScanner.Scan(root.FullName);

            Assert.Contains("TypeScript", scan.TechStack);
            Assert.Contains("Prisma", scan.TechStack);
            Assert.Contains("Prisma Migrations", scan.TechStack);
            Assert.DoesNotContain("EF Core Migrations", scan.TechStack);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task OllamaProjectAnalyst_FallsBackGracefullyWhenOllamaIsOffline()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-offline-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "TASKS.md"), "- [x] Core API\n- [ ] Add UI tests");
            var scan = ProjectFolderScanner.Scan(root.FullName);

            using var handler = new OfflineHandler();
            using var client = new HttpClient(handler);
            var analyst = new OllamaProjectAnalyst(client);

            var report = await analyst.AnalyzeProjectAsync("Offline App", scan, []);

            Assert.Equal("Offline Deep Scan", report.Provider);
            Assert.Equal("deterministic", report.Model);
            Assert.NotNull(report.AiNotice);
            Assert.Contains(report.Tasks, t => t.Category == IntelligenceTaskCategory.Completed && t.Title == "Core API");
            Assert.Contains(report.Tasks, t => t.Category == IntelligenceTaskCategory.Next && t.Title == "Add UI tests");
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DocumentationHealthAuditor_FlagsMissingAndIncompleteDocsWithActionablePrompt()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-docgaps-");
        try
        {
            var docsDir = root.CreateSubdirectory("docs");
            File.WriteAllText(Path.Combine(docsDir.FullName, "architecture.md"), "# Architecture\nTBD");
            File.WriteAllText(Path.Combine(docsDir.FullName, "notes.md"), "# Notes\nTODO: write later");
            var srcDir = root.CreateSubdirectory("src");
            File.WriteAllText(Path.Combine(srcDir.FullName, "Program.cs"), "public class Program { public static void Main() {} }");

            var scan = ProjectFolderScanner.Scan(root.FullName);
            var report = OllamaProjectAnalyst.BuildDeterministicReport("IncompleteApp", scan, []);

            Assert.True(scan.DocumentationHealth.NeedsAttention);
            Assert.Equal(UnderstandingConfidence.Low, scan.DocumentationHealth.Confidence);
            Assert.Contains("README.md", scan.DocumentationHealth.SummaryWarning, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(scan.DocumentationHealth.Gaps, g => g.FilePath == "README.md" && g.Severity == "Critical");
            Assert.Contains(scan.DocumentationHealth.Gaps, g => g.FilePath == "docs/architecture.md");
            Assert.Contains(scan.DocumentationHealth.Gaps, g => g.FilePath == "docs/notes.md");
            Assert.Contains("docs/architecture.md", scan.DocumentationHealth.DocCompletionPrompt, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(report.Tasks, t => t.Category == IntelligenceTaskCategory.Next && t.Title.Contains("Complete project documentation", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(report.KnowledgeNotes, k => k.Title.Contains("Documentation Audit", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DocumentationHealthAuditor_ReportsHighConfidenceForWellDocumentedRepo()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-gooddocs-");
        try
        {
            var docsDir = root.CreateSubdirectory("docs");
            File.WriteAllText(Path.Combine(root.FullName, "README.md"),
                "# Billing Service\nA complete billing and invoicing platform for small businesses with automated tax calculations, recurring invoices, and ledger exports.\n\n## Setup\nRun `dotnet build` and `dotnet test` locally to start the service.");
            File.WriteAllText(Path.Combine(docsDir.FullName, "architecture.md"),
                "# Architecture\nThe service follows a clean layered design with Domain entities, Application services, EF Core SQLite persistence, and a DevExpress desktop client.");
            File.WriteAllText(Path.Combine(docsDir.FullName, "TASKS.md"),
                "# Tasks\n- [x] Setup domain entities and migrations\n- [~] Add PDF invoice export\n- [ ] Wire automated payment reconciliation");
            File.WriteAllText(Path.Combine(docsDir.FullName, "DECISIONS.md"),
                "# Technical Decisions\n- Decision: Use SQLite with EF Core for reliable zero-setup offline persistence and transactional integrity.");

            var scan = ProjectFolderScanner.Scan(root.FullName);

            Assert.Equal(UnderstandingConfidence.High, scan.DocumentationHealth.Confidence);
            Assert.True(scan.DocumentationHealth.Score >= 85);
            Assert.False(scan.DocumentationHealth.NeedsAttention);
            Assert.Empty(scan.DocumentationHealth.SummaryWarning);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void ScannerAndTokenBudgetBuilder_ExtractsEntitiesRoutesAndEnforcesStrictTokenBudget()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-tokens-");
        try
        {
            var prismaDir = root.CreateSubdirectory("prisma");
            var apiDir = root.CreateSubdirectory(Path.Combine("src", "app", "api", "invoices"));
            var docsDir = root.CreateSubdirectory("docs");

            File.WriteAllText(Path.Combine(root.FullName, "Dockerfile"), "FROM node:22");
            File.WriteAllText(Path.Combine(prismaDir.FullName, "schema.prisma"),
                "model Customer { id String @id }\nmodel Invoice { id String @id }\nmodel Payment { id String @id }");
            File.WriteAllText(Path.Combine(apiDir.FullName, "route.ts"),
                "export async function GET() { return new Response('ok'); }");

            // Create many oversized doc files to verify strict token-budget compression
            for (var i = 0; i < 12; i++)
            {
                File.WriteAllText(Path.Combine(docsDir.FullName, $"guide-{i}.md"),
                    $"# Guide {i}\n" + new string('A', 2400) + "\n- [ ] Implement Invoice sync check " + i);
            }

            var scan = ProjectFolderScanner.Scan(root.FullName);
            var (dossier, stats) = TokenBudgetDossierBuilder.Build("InvoiceSaaS", scan, [], [], maxPromptTokens: 1200);
            var report = OllamaProjectAnalyst.BuildDeterministicReport("InvoiceSaaS", scan, []);

            Assert.Contains("Customer", scan.DataEntities);
            Assert.Contains("Invoice", scan.DataEntities);
            Assert.Contains("/api/invoices", scan.ApiEndpoints);
            Assert.Contains("Dockerfile", scan.EntryPoints);
            Assert.True(stats.EstimatedPromptTokens <= 1250, $"Expected compressed dossier within budget, got {stats.EstimatedPromptTokens} tokens.");
            Assert.Contains("DATABASE SCHEMA MODELS", dossier, StringComparison.Ordinal);
            Assert.Contains("/api/invoices", dossier, StringComparison.Ordinal);
            Assert.Contains(report.KnowledgeNotes, n => n.Title.Contains("Data Model & APIs", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(report.TokenBudget);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task LocalRepoSearchIndex_AndDeepExtractor_FindExactCodeChunksRealMilestonesAndCodeGaps()
    {
        var root = Directory.CreateTempSubdirectory("brain-intel-fts5-");
        var indexDir = Directory.CreateTempSubdirectory("brain-intel-fts5-idx-");
        try
        {
            var docsDir = root.CreateSubdirectory("docs");
            var prismaDir = root.CreateSubdirectory("prisma");
            var pageDir = root.CreateSubdirectory(Path.Combine("src", "app", "invoices"));
            var apiDir = root.CreateSubdirectory(Path.Combine("src", "app", "api", "invoices"));

            File.WriteAllText(Path.Combine(docsDir.FullName, "TASKS.md"),
                "# Tasks\n## Phase 2: Billing & iyzico\n- [ ] Add iyzico subscription payment adapter\n- [x] Build invoice tax calculator\n");
            File.WriteAllText(Path.Combine(prismaDir.FullName, "schema.prisma"),
                "model Invoice {\n  id String @id\n  totalAmount Decimal\n  taxRate Float\n}\nmodel Subscription {\n  id String @id\n  planCode String\n}\n");
            File.WriteAllText(Path.Combine(pageDir.FullName, "page.tsx"),
                "export default function InvoicesPage() { return <div>Invoices</div>; }");
            File.WriteAllText(Path.Combine(apiDir.FullName, "route.ts"),
                "export async function POST() {\n  // calculateInvoiceTax helper\n  const secret = 'sk-proj-1234567890abcdef1234567890abcdef';\n  return new Response('ok');\n}");

            var scan = ProjectFolderScanner.Scan(root.FullName);
            var report = OllamaProjectAnalyst.BuildDeterministicReport("HesapDemo", scan, []);

            // Real UI screens, Schema fields, Code Gaps, and real Markdown Milestones
            Assert.Contains("/invoices", scan.UiScreens);
            var invModel = Assert.Single(scan.SchemaModels, m => m.Name == "Invoice");
            Assert.Contains(invModel.Fields, f => f.Contains("totalAmount", StringComparison.Ordinal));
            Assert.Contains(scan.CodeGaps, g => g.Contains("Subscription", StringComparison.Ordinal));
            Assert.Contains(report.Milestones, m => m.Title == "Phase 2: Billing & iyzico");
            var billingTask = Assert.Single(report.Tasks, t => t.Title.Contains("iyzico", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("Phase 2: Billing & iyzico", billingTask.MilestoneTitle);

            // SQLite FTS5 indexing & BM25 search + secret redaction + offline RAG assistant
            var index = new ProjectBrain.Infrastructure.Search.LocalRepoSearchIndex(indexDir.FullName);
            var stats1 = await index.EnsureIndexedAsync(scan);
            Assert.True(stats1.IndexedFiles >= 4);
            Assert.True(stats1.TotalChunks >= 4);

            // Second run should be incremental (0 updated files)
            var stats2 = await index.EnsureIndexedAsync(scan);
            Assert.Equal(0, stats2.UpdatedFiles);

            var hits = await index.SearchAsync(scan.Root, "calculateInvoiceTax invoice", topK: 4);
            Assert.NotEmpty(hits);
            Assert.Contains(hits, h => h.RelativePath.Contains("route.ts", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(hits, h => h.Snippet.Contains("sk-proj-1234567890abcdef", StringComparison.Ordinal));

            // Surgical prompt includes real retrieved code chunks
            var prompt = ProjectBrain.Application.Prompts.CodexTaskPrompt.Generate(
                "HesapDemo", ProjectBrain.Application.Prompts.PromptType.Feature, "Update calculateInvoiceTax", "", scan, [], null, hits);
            Assert.Contains("Retrieved relevant code & schema excerpts", prompt.Content, StringComparison.Ordinal);
            Assert.Contains("calculateInvoiceTax", prompt.Content, StringComparison.Ordinal);

            using var offlineClient = new HttpClient(new OfflineHandler());
            var assistant = new OllamaRepoAssistant(offlineClient, index);
            var answer = await assistant.AskAsync("HesapDemo", scan, "وين كود calculateInvoiceTax؟", useLocalAi: false);
            Assert.Equal("Offline FTS5 Code Search", answer.Provider);
            Assert.NotEmpty(answer.Citations);
            Assert.Contains("route.ts", answer.Answer, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            root.Delete(true);
            indexDir.Delete(true);
        }
    }

    private sealed class FakeOllamaHandler : HttpMessageHandler
    {
        public string LastChatRequestBody { get; private set; } = string.Empty;
        public string? LastFormatValue { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/api/tags")
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""
                        {"models":[
                          {"name":"qwen2.5:1.5b"},
                          {"name":"qwen2.5-coder:1.5b"},
                          {"name":"project-brain-analyst:latest"},
                          {"name":"some-cloud-model:latest"}
                        ]}
                        """, Encoding.UTF8, "application/json")
                };
            }

            LastChatRequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            using var parsed = JsonDocument.Parse(LastChatRequestBody);
            LastFormatValue = parsed.RootElement.GetProperty("format").GetString();

            var aiJson = """
                {
                  "purpose": "Demo project for tracking local reporting workflows.",
                  "summary": "Demo App has completed database setup and is now polishing filters and testing.",
                  "phase": "Testing",
                  "phaseReason": "Core database is ready and test coverage is being expanded.",
                  "milestones": [
                    { "title": "Core Reporting", "description": "Export and filter reporting views", "status": "Active", "source": "README.md" }
                  ],
                  "completed": [
                    { "title": "Setup database", "detail": "Checked off in README", "source": "README.md:3", "milestone": "Core Reporting" }
                  ],
                  "current": [
                    { "title": "Wire DevExpress grid filters", "detail": "Active UI work", "source": "src/Grid.cs", "milestone": "Core Reporting" }
                  ],
                  "blocked": [
                    { "title": "Resolve WAL lock timeout", "reason": "Concurrent backup test failing", "source": "README.md:4", "milestone": "Core Reporting" }
                  ],
                  "next": [
                    { "title": "Add PDF report exporter", "priority": "High", "rationale": "Needed for university demo", "source": "README.md:4", "milestone": "Core Reporting", "implementationHint": "Add ProjectPdfReportExporter using DevExpress XtraPrinting." }
                  ],
                  "decisions": [
                    { "title": "Use local SQLite store", "context": "Single-user desktop", "rationale": "Zero setup and reliable backups", "source": "README.md:1" }
                  ],
                  "knowledgeNotes": [
                    { "title": "Reporting Architecture Overview", "content": "Demo App exports structured status summaries from local SQLite tables.", "source": "README.md" }
                  ]
                }
                """;

            var envelope = JsonSerializer.Serialize(new { message = new { content = aiJson } });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(envelope, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class OfflineHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("Connection refused");
    }
}
