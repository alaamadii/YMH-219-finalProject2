using ProjectBrain.Application.Prompts;

namespace ProjectBrain.Application.AI;

public sealed record AiPromptEnhancementRequest(
    PromptDraft Draft,
    string Model,
    bool ContextApproved,
    int MaxOutputTokens = 2_000);

public sealed record AiPromptEnhancementResult(
    string Content,
    string Provider,
    string Model,
    string ResponseId);

public interface IAiPromptEnhancer
{
    Task<AiPromptEnhancementResult> EnhanceAsync(
        AiPromptEnhancementRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>Protected provider credential storage; implementations must not use SQLite or logs.</summary>
public interface IAiCredentialStore
{
    ValueTask<string?> ReadAsync(CancellationToken cancellationToken = default);

    ValueTask SaveAsync(string credential, CancellationToken cancellationToken = default);

    ValueTask DeleteAsync(CancellationToken cancellationToken = default);
}

public enum AiPromptEnhancementFailure
{
    ApprovalRequired,
    SecretReviewRequired,
    MissingCredential,
    Authentication,
    RateLimited,
    Timeout,
    ProviderUnavailable,
    InvalidResponse
}

public sealed class AiPromptEnhancementException : Exception
{
    public AiPromptEnhancementException(AiPromptEnhancementFailure failure, string message)
        : base(message)
    {
        Failure = failure;
    }

    public AiPromptEnhancementException(
        AiPromptEnhancementFailure failure,
        string message,
        Exception innerException)
        : base(message, innerException)
    {
        Failure = failure;
    }

    public AiPromptEnhancementFailure Failure { get; }
}
