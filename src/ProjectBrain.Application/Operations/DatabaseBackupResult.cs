namespace ProjectBrain.Application.Operations;

public sealed record DatabaseBackupResult(
    string BackupPath,
    DateTimeOffset CreatedAtUtc,
    long Length);
