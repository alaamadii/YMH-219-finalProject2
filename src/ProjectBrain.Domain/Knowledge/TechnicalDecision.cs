namespace ProjectBrain.Domain.Knowledge;

/// <summary>Records why a technical direction was chosen, without claiming it was implemented.</summary>
public sealed class TechnicalDecision
{
    public Guid Id { get; }
    public Guid ProjectId { get; }
    public string Title { get; private set; }
    public string Context { get; private set; }
    public string Rationale { get; private set; }
    public string Alternatives { get; private set; }
    public string Consequences { get; private set; }
    public DecisionStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private TechnicalDecision(Guid id, Guid projectId, string title, string context, string rationale, string alternatives, string consequences, DateTimeOffset now)
    {
        if (id == Guid.Empty) throw new ArgumentException("Decision ID is required.", nameof(id));
        Id = id;
        ProjectId = KnowledgeValidation.Project(projectId);
        Title = KnowledgeValidation.Required(title, nameof(title), 160);
        Context = KnowledgeValidation.Required(context, nameof(context), 4000);
        Rationale = KnowledgeValidation.Required(rationale, nameof(rationale), 4000);
        Alternatives = KnowledgeValidation.Optional(alternatives, nameof(alternatives), 4000);
        Consequences = KnowledgeValidation.Optional(consequences, nameof(consequences), 4000);
        CreatedAtUtc = now.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
        Status = DecisionStatus.Proposed;
    }

    public static TechnicalDecision Create(Guid projectId, string title, string context, string rationale, string? alternatives = null, string? consequences = null, DateTimeOffset? now = null)
        => new(Guid.NewGuid(), projectId, title, context, rationale, alternatives ?? string.Empty, consequences ?? string.Empty, now ?? DateTimeOffset.UtcNow);

    /// <summary>Restore a persisted decision while applying all domain validation.</summary>
    public static TechnicalDecision Rehydrate(
        Guid id,
        Guid projectId,
        string title,
        string context,
        string rationale,
        string? alternatives,
        string? consequences,
        DecisionStatus status,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        KnowledgeValidation.ValidEnum(status);
        if (createdAtUtc.Offset != TimeSpan.Zero || updatedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Persisted decision timestamps must be UTC.");
        if (updatedAtUtc < createdAtUtc)
            throw new ArgumentException("Decision update predates creation.", nameof(updatedAtUtc));

        return new TechnicalDecision(
            id,
            projectId,
            title,
            context,
            rationale,
            alternatives ?? string.Empty,
            consequences ?? string.Empty,
            createdAtUtc)
        {
            Status = status,
            UpdatedAtUtc = updatedAtUtc
        };
    }

    public void UpdateDetails(string title, string context, string rationale, string? alternatives, string? consequences, DateTimeOffset? now = null)
    {
        if (Status is DecisionStatus.Superseded or DecisionStatus.Rejected)
            throw new InvalidOperationException("Closed decisions cannot be edited.");
        var validTitle = KnowledgeValidation.Required(title, nameof(title), 160);
        var validContext = KnowledgeValidation.Required(context, nameof(context), 4000);
        var validRationale = KnowledgeValidation.Required(rationale, nameof(rationale), 4000);
        var validAlternatives = KnowledgeValidation.Optional(alternatives, nameof(alternatives), 4000);
        var validConsequences = KnowledgeValidation.Optional(consequences, nameof(consequences), 4000);
        var timestamp = KnowledgeValidation.Timestamp(now, UpdatedAtUtc);
        Title = validTitle;
        Context = validContext;
        Rationale = validRationale;
        Alternatives = validAlternatives;
        Consequences = validConsequences;
        UpdatedAtUtc = timestamp;
    }

    public void ChangeStatus(DecisionStatus next, DateTimeOffset? now = null)
    {
        KnowledgeValidation.ValidEnum(next);
        if (next == Status) return;
        if (Status != DecisionStatus.Proposed && next == DecisionStatus.Proposed)
            throw new InvalidOperationException("A finalized decision cannot return to Proposed.");
        if (Status is DecisionStatus.Superseded or DecisionStatus.Rejected)
            throw new InvalidOperationException("Closed decisions cannot change status.");
        if (Status == DecisionStatus.Proposed && next == DecisionStatus.Superseded)
            throw new InvalidOperationException("A decision must be accepted before it can be superseded.");
        var timestamp = KnowledgeValidation.Timestamp(now, UpdatedAtUtc);
        Status = next;
        UpdatedAtUtc = timestamp;
    }
}
