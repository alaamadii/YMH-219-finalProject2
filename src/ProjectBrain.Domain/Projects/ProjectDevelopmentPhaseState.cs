namespace ProjectBrain.Domain.Projects;

/// <summary>Project-owned development-phase state with explicit sequential transitions.</summary>
public sealed class ProjectDevelopmentPhaseState
{
    private ProjectDevelopmentPhaseState(
        Guid projectId,
        ProjectDevelopmentPhase phase,
        DateTimeOffset updatedAtUtc)
    {
        if (projectId == Guid.Empty)
            throw new ArgumentException("Project ID is required.", nameof(projectId));
        if (!Enum.IsDefined(phase))
            throw new ArgumentOutOfRangeException(nameof(phase));

        ProjectId = projectId;
        Phase = phase;
        UpdatedAtUtc = updatedAtUtc.ToUniversalTime();
    }

    public Guid ProjectId { get; }
    public ProjectDevelopmentPhase Phase { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static ProjectDevelopmentPhaseState Create(
        Guid projectId,
        DateTimeOffset? now = null) => new(
            projectId,
            ProjectDevelopmentPhase.Unknown,
            now ?? DateTimeOffset.UtcNow);

    /// <summary>Restore persisted state without replaying historical transitions.</summary>
    public static ProjectDevelopmentPhaseState Rehydrate(
        Guid projectId,
        ProjectDevelopmentPhase phase,
        DateTimeOffset updatedAtUtc)
    {
        if (updatedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Persisted phase timestamp must be UTC.", nameof(updatedAtUtc));
        return new ProjectDevelopmentPhaseState(projectId, phase, updatedAtUtc);
    }

    public void ChangePhase(ProjectDevelopmentPhase next, DateTimeOffset? now = null)
    {
        if (!Enum.IsDefined(next))
            throw new ArgumentOutOfRangeException(nameof(next));
        if (next == Phase) return;
        if (!IsAllowedTransition(Phase, next))
            throw new InvalidOperationException($"Development phase cannot change from {Phase} to {next}.");

        var timestamp = (now ?? DateTimeOffset.UtcNow).ToUniversalTime();
        if (timestamp < UpdatedAtUtc)
            throw new ArgumentOutOfRangeException(nameof(now), "Timestamp cannot precede the previous update.");

        Phase = next;
        UpdatedAtUtc = timestamp;
    }

    private static bool IsAllowedTransition(
        ProjectDevelopmentPhase current,
        ProjectDevelopmentPhase next) => (current, next) switch
        {
            (ProjectDevelopmentPhase.Unknown, ProjectDevelopmentPhase.Requirements) => true,
            (ProjectDevelopmentPhase.Requirements, ProjectDevelopmentPhase.Design) => true,
            (ProjectDevelopmentPhase.Design,
                ProjectDevelopmentPhase.Requirements or ProjectDevelopmentPhase.Implementation) => true,
            (ProjectDevelopmentPhase.Implementation,
                ProjectDevelopmentPhase.Design or ProjectDevelopmentPhase.Testing) => true,
            (ProjectDevelopmentPhase.Testing, ProjectDevelopmentPhase.Implementation) => true,
            _ => false
        };
}
