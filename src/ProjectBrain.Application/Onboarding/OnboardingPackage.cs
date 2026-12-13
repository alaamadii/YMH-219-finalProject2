using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Application.Onboarding;

public sealed record OnboardingPackage(
    int SchemaVersion,
    DateTimeOffset ExportedAtUtc,
    OnboardingProject Project,
    IReadOnlyList<OnboardingMilestone> Milestones,
    IReadOnlyList<OnboardingTask> Tasks,
    IReadOnlyList<OnboardingDependency> Dependencies,
    IReadOnlyList<OnboardingKnowledge> Knowledge,
    IReadOnlyList<OnboardingDecision> Decisions,
    IReadOnlyList<OnboardingEvidence> Evidence,
    IReadOnlyList<OnboardingKnowledgeTag>? KnowledgeTags = null);

public sealed record OnboardingProject(
    Guid Id,
    string Name,
    string Description,
    ProjectLifecycle Lifecycle,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    ProjectDevelopmentPhase? DevelopmentPhase = null,
    DateTimeOffset? DevelopmentPhaseUpdatedAtUtc = null);

public sealed record OnboardingMilestone(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Description,
    MilestoneStatus Status,
    DateTimeOffset? DueAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record OnboardingTask(
    Guid Id,
    Guid ProjectId,
    Guid? MilestoneId,
    string Title,
    string Description,
    PlanningTaskStatus Status,
    TaskPriority Priority,
    string? BlockReason,
    DateTimeOffset? DueAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record OnboardingDependency(Guid TaskId, Guid PrerequisiteId);

public sealed record OnboardingKnowledge(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Content,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record OnboardingKnowledgeTag(Guid KnowledgeId, string Name);

public sealed record OnboardingDecision(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Context,
    string Rationale,
    string Alternatives,
    string Consequences,
    DecisionStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record OnboardingEvidence(
    Guid Id,
    Guid ProjectId,
    Guid? TaskId,
    EvidenceKind Kind,
    string Label,
    string Url,
    DateTimeOffset CreatedAtUtc);
