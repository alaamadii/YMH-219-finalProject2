namespace ProjectBrain.Application.Prompts;

/// <summary>Editable local draft. No execution or network transmission has occurred.</summary>
public sealed record PromptDraft(
    string Content,
    IReadOnlyList<SecretRiskFinding> SecretRiskFindings)
{
    public bool RequiresReview => SecretRiskFindings.Count > 0;
}
