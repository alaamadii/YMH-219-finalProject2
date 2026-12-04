using ProjectBrain.Application.Prompts;

namespace ProjectBrain.Application.Onboarding;

public sealed record ProjectBrief(
    string Content,
    IReadOnlyList<SecretRiskFinding> SecretRiskFindings)
{
    public bool RequiresReview => SecretRiskFindings.Count > 0;
}
