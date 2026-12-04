namespace ProjectBrain.Application.Onboarding;

public interface IOnboardingPackageCodec
{
    Task WriteAsync(
        OnboardingPackage package,
        string destinationPath,
        CancellationToken cancellationToken = default);

    Task<OnboardingPackage> ReadAsync(
        string sourcePath,
        CancellationToken cancellationToken = default);
}
