using ProjectBrain.Application.Folders;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.AI;

public enum IntelligenceTaskCategory
{
    Next,
    Current,
    Completed,
    Blocked
}

public sealed record ExtractedMilestoneItem(
    string Title,
    string Description,
    MilestoneStatus Status,
    string Source,
    bool AlreadyTracked,
    bool SelectedByDefault);

public sealed record ExtractedTaskItem(
    string Title,
    string Description,
    IntelligenceTaskCategory Category,
    TaskPriority Priority,
    string Source,
    bool AlreadyTracked,
    bool SelectedByDefault,
    string? MilestoneTitle = null,
    string? ImplementationHint = null);

public sealed record ExtractedDecisionItem(
    string Title,
    string Context,
    string Rationale,
    string Source,
    bool SelectedByDefault,
    bool AcceptOnSync = true);

public sealed record ExtractedKnowledgeItem(
    string Title,
    string Content,
    string Source,
    bool SelectedByDefault);

public sealed record TokenBudgetStats(
    int EstimatedPromptTokens,
    int MaxPromptTokens,
    int TotalRepoFiles,
    int SectionsIncluded)
{
    public string DisplaySummary =>
        $"Compressed {TotalRepoFiles:N0} files → ~{EstimatedPromptTokens:N0} / {MaxPromptTokens:N0} tokens ({SectionsIncluded} signal tiers)";
}

public sealed record ProjectIntelligenceReport(
    string ProjectPurpose,
    string ExecutiveSummary,
    ProjectDevelopmentPhase RecommendedPhase,
    string PhaseReason,
    string Provider,
    string Model,
    string? AiNotice,
    IReadOnlyList<string> TechStack,
    GitWorkspaceSnapshot Git,
    IReadOnlyList<ExtractedMilestoneItem> Milestones,
    IReadOnlyList<ExtractedTaskItem> Tasks,
    IReadOnlyList<ExtractedDecisionItem> Decisions)
{
    public IReadOnlyList<ExtractedKnowledgeItem> KnowledgeNotes { get; init; } = [];
    public DocumentationHealthReport DocumentationHealth { get; init; } = DocumentationHealthReport.Empty;
    public TokenBudgetStats? TokenBudget { get; init; }
}

/// <summary>
/// Analyzes a scanned repository folder (combining Git history, code modules &amp; symbols,
/// data entities, API routes, documentation completeness audit, Markdown docs, and token-budgeted
/// local LLM reasoning) to extract Purpose, Milestones, Tasks, Knowledge Notes, and Decisions.
/// </summary>
public interface IProjectIntelligenceAnalyzer
{
    Task<IReadOnlyList<string>> ListInstalledModelsAsync(CancellationToken cancellationToken = default);

    Task<ProjectIntelligenceReport> AnalyzeProjectAsync(
        string projectName,
        FolderAnalysis scan,
        IReadOnlyList<TaskSnapshot> existingTasks,
        IReadOnlyList<MilestoneRecord>? existingMilestones = null,
        string? preferredModel = null,
        bool useLocalAi = true,
        CancellationToken cancellationToken = default);
}
