namespace ProjectBrain.Application.Onboarding;

public sealed record OnboardingImportResult(
    Guid SourceProjectId,
    Guid ImportedProjectId,
    int MilestoneCount,
    int TaskCount,
    int KnowledgeCount,
    int DecisionCount,
    int EvidenceCount);
