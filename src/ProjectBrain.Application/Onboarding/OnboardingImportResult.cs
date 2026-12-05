namespace ProjectBrain.Application.Onboarding;

public sealed record OnboardingImportResult(
    Guid SourceProjectId,
    Guid ImportedProjectId,
    int MilestoneCount,
    int TaskCount,
    int KnowledgeCount,
    int KnowledgeTagCount,
    int DecisionCount,
    int EvidenceCount);
