namespace ProjectBrain.Application.Prompts;

/// <summary>A conservative local warning; absence of findings is not proof that content is safe.</summary>
public sealed record SecretRiskFinding(string Kind, string Source);
