namespace ProjectBrain.Application.Operations;

public interface IDatabaseRecoveryService
{
    Task<DatabaseBackupResult> CreateBackupAsync(
        string destinationPath,
        CancellationToken cancellationToken = default);

    Task<DatabaseRestoreResult> RestoreAsync(
        string backupPath,
        CancellationToken cancellationToken = default);
}
