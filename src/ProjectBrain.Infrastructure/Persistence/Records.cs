namespace ProjectBrain.Infrastructure.Persistence;

// Persistence records deliberately separate EF materialization from domain invariants.
// Aggregate stores validate project/task rehydration; remaining record types are not yet exposed.
public sealed class ProjectRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string? SetupJson { get; set; }
    public int Lifecycle { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public long Revision { get; set; } = 1;
    public ProjectDevelopmentPhaseRow DevelopmentPhase { get; set; } = null!;
    public List<MilestoneRow> Milestones { get; set; } = [];
    public List<TaskRow> Tasks { get; set; } = [];
}

public sealed class ProjectDevelopmentPhaseRow
{
    public Guid ProjectId { get; set; }
    public int Phase { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public long Revision { get; set; } = 1;
    public ProjectRow Project { get; set; } = null!;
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
    public long Revision { get; set; } = 1;
    public long? ArchivedAtUtcTicks { get; set; }
    public ProjectRow Project { get; set; } = null!;
}

public sealed class TaskRow
{
    public string? PlanJson { get; set; }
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
    public long Revision { get; set; } = 1;
    public long? ArchivedAtUtcTicks { get; set; }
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
    public string? MemoryJson { get; set; }
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public long Revision { get; set; } = 1;
    public long? ArchivedAtUtcTicks { get; set; }
    public List<KnowledgeTagRow> Tags { get; set; } = [];
}

public sealed class KnowledgeTagRow
{
    public Guid ProjectId { get; set; }
    public Guid KnowledgeId { get; set; }
    public string Name { get; set; } = "";
    public KnowledgeRow Knowledge { get; set; } = null!;
}

public sealed class DecisionRow
{
    public string? MemoryJson { get; set; }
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
    public long Revision { get; set; } = 1;
    public long? ArchivedAtUtcTicks { get; set; }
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
    public long? ArchivedAtUtcTicks { get; set; }
}

public sealed class ActivityEventRow
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public int Kind { get; set; }
    public int EntityType { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public int Origin { get; set; }
    public string Summary { get; set; } = "";
    public long OccurredAtUtcTicks { get; set; }
}
