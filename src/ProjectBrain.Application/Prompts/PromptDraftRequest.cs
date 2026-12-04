using ProjectBrain.Application.Planning;

namespace ProjectBrain.Application.Prompts;

public sealed record PromptDraftRequest(
    Guid ProjectId,
    string ProjectName,
    string? ProjectDescription,
    PromptType Type,
    IReadOnlyList<TaskSnapshot> Tasks,
    IReadOnlyList<PromptContextItem> Context,
    string? AdditionalInstructions = null);
