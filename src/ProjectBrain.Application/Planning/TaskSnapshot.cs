using ProjectBrain.Domain.Planning;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Application.Planning;

/// <summary>Immutable task read model; no EF tracking or implicit domain rehydration.</summary>
public sealed record TaskSnapshot(
    Guid Id, Guid ProjectId, Guid? MilestoneId, string Title, string Description,
    PlanningTaskStatus Status, TaskPriority Priority, string? BlockReason, DateTimeOffset? DueAtUtc,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, long Revision);
