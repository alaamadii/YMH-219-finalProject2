namespace ProjectBrain.Application.Onboarding;

public interface IOnboardingImportService
{
    Task<OnboardingImportResult> ImportAsync(
        OnboardingPackage package,
        CancellationToken cancellationToken = default);
}
