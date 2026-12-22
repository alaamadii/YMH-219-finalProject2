using System.Net.Http;
using ProjectBrain.Application.Activity;
using ProjectBrain.Application.AI;
using ProjectBrain.Application.Dashboard;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Onboarding;
using ProjectBrain.Application.Operations;
using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;
using ProjectBrain.Application.Search;
using ProjectBrain.Infrastructure.AI;
using ProjectBrain.Infrastructure.Onboarding;
using ProjectBrain.Infrastructure.Persistence;
using ProjectBrain.Infrastructure.Search;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;

namespace ProjectBrain.Desktop;

/// <summary>Presentation composition root; business operations remain in application services.</summary>
public sealed class DesktopServices : IDisposable
{
    private readonly HttpClient httpClient = new();

    private readonly HttpClient localClient = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }) { Timeout = TimeSpan.FromMinutes(4) };
    private DesktopServices(string databasePath)
    {
        DatabasePath = databasePath;
        var factory = new ProjectBrainContextFactory(databasePath);
        var projectRepository = new SqliteProjectRepository(factory);
        ProjectAggregates = new ProjectAggregateStore(factory);
        PhaseStore = new SqliteProjectDevelopmentPhaseStore(factory);
        MilestoneStore = new SqliteMilestoneStore(factory);
        TaskStore = new SqliteTaskStore(factory);
        TaskAggregates = new TaskAggregateStore(factory);
        KnowledgeStore = new SqliteKnowledgeEntryStore(factory);
        DecisionStore = new SqliteTechnicalDecisionStore(factory);
        EvidenceStore = new SqliteEvidenceStore(factory);
        TagStore = new SqliteKnowledgeTagStore(factory);
        Activity = new SqliteActivityEventStore(factory);

        Setup = projectRepository;
        Projects = new ProjectWorkspaceService(projectRepository, ProjectAggregates);
        Phases = new ProjectDevelopmentPhaseService(PhaseStore);
        Planning = new PlanningWorkspaceService(MilestoneStore, TaskStore, TaskAggregates);
        Knowledge = new KnowledgeWorkspaceService(KnowledgeStore, DecisionStore, EvidenceStore, TagStore);
        Dashboard = new ProjectDashboardService(projectRepository, MilestoneStore, TaskStore, Activity, PhaseStore);
        Analyzer = new ProjectAnalyzer(Dashboard, Setup, Knowledge);
        Assistant = new ProjectAssistant(Analyzer, Knowledge);
        Archive = new ProjectContentArchiveService(new SqliteProjectContentArchiveStore(factory));
        OnboardingCodec = new JsonOnboardingPackageCodec();
        OnboardingImport = new SqliteOnboardingImportService(factory);
        Recovery = new LocalDatabaseRecoveryService(databasePath);
        CredentialStore = new WindowsCredentialStore();
        LocalAi = new OllamaPromptEnhancer(localClient);
        ProjectAnalyst = new OllamaProjectAnalyst(localClient);
        RepoSearch = new LocalRepoSearchIndex(Path.Combine(Path.GetDirectoryName(databasePath) ?? Path.GetTempPath(), "search-index"));
        RepoAssistant = new OllamaRepoAssistant(localClient, RepoSearch);
        AiEnhancer = new OpenAiPromptEnhancer(httpClient, CredentialStore);
    }

    public string DatabasePath { get; }
    public IProjectSetupStore Setup { get; }
    public ProjectWorkspaceService Projects { get; }
    public ProjectDevelopmentPhaseService Phases { get; }
    public PlanningWorkspaceService Planning { get; }
    public KnowledgeWorkspaceService Knowledge { get; }
    public ProjectAssistant Assistant { get; }
    public ProjectAnalyzer Analyzer { get; }
    public ProjectDashboardService Dashboard { get; }
    public ProjectContentArchiveService Archive { get; }
    public IActivityEventStore Activity { get; }
    public IOnboardingPackageCodec OnboardingCodec { get; }
    public IOnboardingImportService OnboardingImport { get; }
    public IDatabaseRecoveryService Recovery { get; }
    public IAiCredentialStore CredentialStore { get; }
    public OllamaPromptEnhancer LocalAi { get; }
    public IProjectIntelligenceAnalyzer ProjectAnalyst { get; }
    public IRepoSearchIndex RepoSearch { get; }
    public IRepoAssistant RepoAssistant { get; }
    public IAiPromptEnhancer AiEnhancer { get; }
    public IProjectAggregateStore ProjectAggregates { get; }
    public IProjectDevelopmentPhaseStore PhaseStore { get; }
    public IMilestoneStore MilestoneStore { get; }
    public ITaskStore TaskStore { get; }
    public ITaskAggregateStore TaskAggregates { get; }
    public IKnowledgeEntryStore KnowledgeStore { get; }
    public ITechnicalDecisionStore DecisionStore { get; }
    public IEvidenceStore EvidenceStore { get; }
    public IKnowledgeTagStore TagStore { get; }

    public static async Task<DesktopServices> CreateAsync(string? databasePath = null)
    {
        var path = databasePath ?? LocalDatabase.DefaultPath;
        await LocalDatabase.InitializeAsync(path);
        return new DesktopServices(path);
    }

    public async Task<OnboardingExportPreview> BuildExportAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var project = (await ProjectAggregates.LoadAsync(projectId, cancellationToken))?.Aggregate
            ?? throw new ProjectNotFoundException(projectId);
        var phase = (await PhaseStore.LoadAsync(projectId, cancellationToken))?.Aggregate
            ?? throw new InvalidDataException("Project development phase is missing.");
        var milestones = await ReadAllAsync((offset) => MilestoneStore.ListAsync(projectId, 100, offset, cancellationToken));
        var taskSnapshots = await ReadAllAsync((offset) => TaskStore.ListAsync(projectId, 100, offset, cancellationToken));
        var knowledge = await ReadAllAsync((offset) => KnowledgeStore.ListAsync(projectId, 100, offset, cancellationToken));
        var decisions = await ReadAllAsync((offset) => DecisionStore.ListAsync(projectId, 100, offset, cancellationToken));
        var evidence = await ReadAllAsync((offset) => EvidenceStore.ListAsync(projectId, 100, offset, cancellationToken));
        var tasks = new List<ProjectTask>(taskSnapshots.Count);
        foreach (var snapshot in taskSnapshots)
            tasks.Add((await TaskAggregates.LoadAsync(projectId, snapshot.Id, cancellationToken))?.Aggregate
                ?? throw new InvalidDataException("A task changed while preparing the export. Retry."));
        var tags = new List<OnboardingKnowledgeTag>();
        foreach (var entry in knowledge)
        {
            var entryTags = await TagStore.ListAsync(projectId, entry.Aggregate.Id, cancellationToken);
            tags.AddRange(entryTags.Select(tag => new OnboardingKnowledgeTag(entry.Aggregate.Id, tag.Name)));
        }
        return OnboardingPackageBuilder.Build(
            project,
            milestones.Select(item => item.Aggregate).ToArray(),
            tasks,
            await TaskStore.ListDependenciesAsync(projectId, cancellationToken),
            knowledge.Select(item => item.Aggregate).ToArray(),
            decisions.Select(item => item.Aggregate).ToArray(),
            evidence,
            DateTimeOffset.UtcNow,
            tags,
            phase);
    }

    public async Task<ProjectBrief> CreateBriefAsync(Guid projectId, string? setupInstructions = null, CancellationToken cancellationToken = default)
    {
        var preview = await BuildExportAsync(projectId, cancellationToken);
        var dashboard = await Dashboard.GetAsync(projectId, cancellationToken: cancellationToken);
        return ProjectBriefGenerator.Generate(preview.Package, dashboard.NextActions, setupInstructions);
    }

    private static async Task<IReadOnlyList<T>> ReadAllAsync<T>(Func<int, Task<IReadOnlyList<T>>> page)
    {
        var items = new List<T>();
        while (true)
        {
            var batch = await page(items.Count);
            if (batch.Count == 0) return items;
            items.AddRange(batch);
            if (items.Count > OnboardingPackageValidator.MaximumRecordsPerSection)
                throw new InvalidDataException("The project exceeds the supported export size.");
            if (batch.Count < 100) return items;
        }
    }

    public void Dispose() { localClient.Dispose(); httpClient.Dispose(); }
}
