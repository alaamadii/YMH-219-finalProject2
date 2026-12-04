namespace ProjectBrain.Application.Operations;

public sealed record DatabaseRestoreResult(
    string RestoredFromPath,
    string SafetyBackupPath,
    DateTimeOffset RestoredAtUtc);
