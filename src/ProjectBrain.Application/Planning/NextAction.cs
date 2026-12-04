using ProjectBrain.Domain.Planning;

namespace ProjectBrain.Application.Planning;

public enum NextActionKind
{
    ContinueTask = 0,
    ResolveBlocker = 1,
    StartTask = 2
}

/// <summary>An explainable deterministic suggestion; it does not claim work was performed.</summary>
public sealed record NextAction(
    Guid TaskId,
    string Title,
    NextActionKind Kind,
    TaskPriority Priority,
    DateTimeOffset? DueAtUtc,
    string Explanation);
