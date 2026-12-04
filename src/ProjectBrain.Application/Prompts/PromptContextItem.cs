namespace ProjectBrain.Application.Prompts;

/// <summary>Explicitly selected project context with a human-readable source label.</summary>
public sealed record PromptContextItem(string Source, string Title, string Content);
