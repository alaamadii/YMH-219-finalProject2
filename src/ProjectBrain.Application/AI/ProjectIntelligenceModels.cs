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
    string? MilestoneTitle = null);

public sealed record ExtractedDecisionItem(
    string Title,
    string Context,
    string Rationale,
    string Source,
    bool SelectedByDefault,
    bool AcceptOnSync = true);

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
    IReadOnlyList<ExtractedDecisionItem> Decisions);

/// <summary>
/// Analyzes a scanned repository folder (combining Git history, code modules &amp; symbols,
/// Markdown docs, and structured local LLM reasoning) to extract Purpose, Milestones,
/// Done, Current, Blocked, Next tasks, recommended development phase, and technical decisions.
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
