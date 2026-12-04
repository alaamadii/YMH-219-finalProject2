using ProjectBrain.Application.Prompts;

namespace ProjectBrain.Application.Onboarding;

public sealed record OnboardingExportPreview(
    OnboardingPackage Package,
    IReadOnlyList<SecretRiskFinding> RedactionFindings)
{
    public bool RequiresReview => RedactionFindings.Count > 0;
}
