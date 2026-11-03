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

    private TechnicalDecision(Guid projectId, string title, string context, string rationale, string alternatives, string consequences, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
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
        => new(projectId, title, context, rationale, alternatives ?? string.Empty, consequences ?? string.Empty, now ?? DateTimeOffset.UtcNow);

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
