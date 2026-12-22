using ProjectBrain.Domain.Planning;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Application.Planning;

/// <summary>Immutable task read model; no EF tracking or implicit domain rehydration.</summary>
public sealed record TaskSnapshot(
    Guid Id, Guid ProjectId, Guid? MilestoneId, string Title, string Description,
    PlanningTaskStatus Status, TaskPriority Priority, string? BlockReason, DateTimeOffset? DueAtUtc,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, long Revision)
{
    public TaskPlan Plan { get; init; } = new();
    public BoardColumn Column => Plan.Column(Status);
    public bool IsOverdue(DateOnly today) => Column != BoardColumn.Done && DueAtUtc.HasValue &&
        DateOnly.FromDateTime(DueAtUtc.Value.LocalDateTime) < today;
    public string SubtaskProgress
    {
        get
        {
            var items = Plan.Subtasks().ToArray();
            return items.Length == 0 ? "" : $"{items.Count(s => s.Done)}/{items.Length}";
        }
    }
}
