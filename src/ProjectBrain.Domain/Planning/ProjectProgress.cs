namespace ProjectBrain.Domain.Planning;

/// <summary>Immutable, count-based snapshot; no implied verification or AI assessment.</summary>
public sealed record ProjectProgress(
    int Total,
    int Planned,
    int InProgress,
    int Blocked,
    int Completed,
    int Verified)
{
    public int Finished => Completed + Verified;
    public int Outstanding => Total - Finished;
    public decimal? CompletionPercent => Total == 0 ? null : decimal.Round(100m * Finished / Total, 2);
    public decimal? VerificationPercent => Total == 0 ? null : decimal.Round(100m * Verified / Total, 2);
}
