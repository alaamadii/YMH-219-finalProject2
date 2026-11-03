namespace ProjectBrain.Infrastructure.Persistence;

// Internal persistence models deliberately separate EF materialization from domain invariants.
// Application-layer mapping and validated rehydration will be introduced in P2.2/P2.3.
public sealed class ProjectRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int Lifecycle { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public List<MilestoneRow> Milestones { get; set; } = [];
    public List<TaskRow> Tasks { get; set; } = [];
}

public sealed class MilestoneRow
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int Status { get; set; }
    public DateTimeOffset? DueAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public ProjectRow Project { get; set; } = null!;
}

public sealed class TaskRow
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? MilestoneId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int Status { get; set; }
    public int Priority { get; set; }
    public string? BlockReason { get; set; }
    public DateTimeOffset? DueAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public ProjectRow Project { get; set; } = null!;
    public MilestoneRow? Milestone { get; set; }
}

public sealed class TaskDependencyRow
{
    public Guid ProjectId { get; set; }
    public Guid TaskId { get; set; }
    public Guid PrerequisiteId { get; set; }
}

public sealed class KnowledgeRow
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class DecisionRow
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = "";
    public string Context { get; set; } = "";
    public string Rationale { get; set; } = "";
    public string Alternatives { get; set; } = "";
    public string Consequences { get; set; } = "";
    public int Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class EvidenceRow
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? TaskId { get; set; }
    public int Kind { get; set; }
    public string Label { get; set; } = "";
    public string Url { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; }
}
