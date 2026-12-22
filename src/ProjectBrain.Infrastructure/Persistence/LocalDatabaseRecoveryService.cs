using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Operations;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Creates validated online backups and restores a complete local database.</summary>
public sealed class LocalDatabaseRecoveryService : IDatabaseRecoveryService
{
    private const int AutomaticBackupRetention = 5;
    private readonly string databasePath;
    private readonly TimeProvider timeProvider;
    private readonly Action<DatabaseRecoveryFaultPoint>? injectFault;

    public LocalDatabaseRecoveryService(string databasePath, TimeProvider? timeProvider = null)
        : this(databasePath, timeProvider, null)
    {
    }

    internal LocalDatabaseRecoveryService(
        string databasePath,
        TimeProvider? timeProvider,
        Action<DatabaseRecoveryFaultPoint>? injectFault)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        this.databasePath = Path.GetFullPath(databasePath);
        this.timeProvider = timeProvider ?? TimeProvider.System;
        this.injectFault = injectFault;
    }

    public async Task<DatabaseBackupResult> CreateBackupAsync(
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        var backupPath = ValidateBackupPath(destinationPath, mustExist: false);
        if (File.Exists(backupPath))
            throw new IOException("Backup destination already exists; existing backups are never overwritten.");

        var parent = Path.GetDirectoryName(backupPath)
            ?? throw new ArgumentException("Backup path must have a parent directory.", nameof(destinationPath));
        Directory.CreateDirectory(parent);
        var temporaryPath = backupPath + ".partial-" + Guid.NewGuid().ToString("N");
        await using var operationLock = await LocalDatabase.AcquireDatabaseLockAsync(databasePath, cancellationToken);
        EnsureSourceDatabaseExists();

        try
        {
            await CopyDatabaseOnlineAsync(
                databasePath,
                temporaryPath,
                DatabaseRecoveryFaultPoint.BackupDestinationCreated,
                completedFaultPoint: null,
                cancellationToken);
            await ValidateDatabaseAsync(temporaryPath, requireCurrentSchema: true, cancellationToken);
            DeleteDatabaseSidecars(temporaryPath);
            File.Move(temporaryPath, backupPath, overwrite: false);
            var file = new FileInfo(backupPath);
            return new DatabaseBackupResult(backupPath, timeProvider.GetUtcNow(), file.Length);
        }
        catch
        {
            TryDeleteExactFile(temporaryPath);
            TryDeleteDatabaseSidecars(temporaryPath);
            throw;
        }
    }

    public async Task<DatabaseRestoreResult> RestoreAsync(
        string backupPath,
        CancellationToken cancellationToken = default)
    {
        var sourceBackupPath = ValidateBackupPath(backupPath, mustExist: true);
        if (PathsEqual(sourceBackupPath, databasePath))
            throw new ArgumentException("The active database cannot be used as its own restore source.", nameof(backupPath));
        RejectReparsePoint(sourceBackupPath);
        await ValidateDatabaseAsync(sourceBackupPath, requireCurrentSchema: true, cancellationToken);

        var restoredAtUtc = timeProvider.GetUtcNow();
        var token = restoredAtUtc.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture) +
            "-" + Guid.NewGuid().ToString("N");
        var safetyBackupPath = databasePath + ".pre-restore-" + token + ".bak";
        var temporaryPath = databasePath + ".restore-" + token + ".tmp";
        var rollbackPath = databasePath + ".restore-" + token + ".rollback";

        await using (var operationLock = await LocalDatabase.AcquireDatabaseLockAsync(databasePath, cancellationToken))
        {
            EnsureSourceDatabaseExists();
            var activeReplaced = false;
            try
            {
                await CopyDatabaseOnlineAsync(
                    databasePath,
                    safetyBackupPath,
                    destinationCreatedFaultPoint: null,
                    DatabaseRecoveryFaultPoint.RestoreSafetyBackupCompleted,
                    cancellationToken);
                await ValidateDatabaseAsync(safetyBackupPath, requireCurrentSchema: true, cancellationToken);
                DeleteDatabaseSidecars(safetyBackupPath);
                await CopyDatabaseOnlineAsync(
                    sourceBackupPath,
                    temporaryPath,
                    DatabaseRecoveryFaultPoint.RestoreTemporaryDestinationCreated,
                    completedFaultPoint: null,
                    cancellationToken);
                await ValidateDatabaseAsync(temporaryPath, requireCurrentSchema: true, cancellationToken);
                DeleteDatabaseSidecars(temporaryPath);

                await CheckpointAndCloseAsync(databasePath, cancellationToken);
                ReleaseActivePool();
                CheckExclusiveAccess();
                DeleteExactFileIfPresent(databasePath + "-wal");
                DeleteExactFileIfPresent(databasePath + "-shm");
                Inject(DatabaseRecoveryFaultPoint.BeforeActiveReplace);
                File.Replace(temporaryPath, databasePath, rollbackPath, ignoreMetadataErrors: true);
                activeReplaced = true;
                Inject(DatabaseRecoveryFaultPoint.AfterActiveReplace);
                await ValidateDatabaseAsync(databasePath, requireCurrentSchema: true, cancellationToken);
                DeleteExactFileIfPresent(rollbackPath);
            }
            catch (Exception operationException)
            {
                Exception? rollbackException = null;
                if (activeReplaced && File.Exists(rollbackPath))
                {
                    try
                    {
                        ReleaseActivePool();
                        TryDeleteExactFile(databasePath + "-wal");
                        TryDeleteExactFile(databasePath + "-shm");
                        File.Replace(rollbackPath, databasePath, destinationBackupFileName: null, ignoreMetadataErrors: true);
                        await ValidateDatabaseAsync(
                            databasePath,
                            requireCurrentSchema: true,
                            CancellationToken.None);
                        activeReplaced = false;
                    }
                    catch (Exception exception)
                    {
                        rollbackException = exception;
                    }
                }

                TryDeleteExactFile(temporaryPath);
                TryDeleteDatabaseSidecars(temporaryPath);
                if (rollbackException is null)
                {
                    TryDeleteExactFile(rollbackPath);
                    TryDeleteDatabaseSidecars(rollbackPath);
                    TryDeleteExactFile(safetyBackupPath);
                    TryDeleteDatabaseSidecars(safetyBackupPath);
                    throw;
                }

                throw new InvalidOperationException(
                    $"Restore failed and automatic rollback also failed. Preserve the safety backup at '{safetyBackupPath}'.",
                    new AggregateException(operationException, rollbackException));
            }
        }

        TryPruneAutomaticBackups();
        return new DatabaseRestoreResult(sourceBackupPath, safetyBackupPath, restoredAtUtc);
    }

    private void ReleaseActivePool()
    {
        using var context = new ProjectBrainDbContext(LocalDatabase.Options(databasePath));
        SqliteConnection.ClearPool((SqliteConnection)context.Database.GetDbConnection());
    }

    private void CheckExclusiveAccess()
    {
        // Reject other Windows handles before touching the active WAL or rollback files.
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            using var probe = File.Open(databasePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
        {
            throw new IOException("Database in use. Close other project windows and retry restore.", ex);
        }
    }

    private async Task ValidateDatabaseAsync(
        string path,
        bool requireCurrentSchema,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection(path, SqliteOpenMode.ReadOnly);
        await connection.OpenAsync(cancellationToken);
        await using (var check = connection.CreateCommand())
        {
            check.CommandText = "PRAGMA quick_check";
            var result = await check.ExecuteScalarAsync(cancellationToken);
            if (!string.Equals(Convert.ToString(result, CultureInfo.InvariantCulture), "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SQLite integrity validation failed.");
        }
        await using (var foreignKeys = connection.CreateCommand())
        {
            foreignKeys.CommandText = "PRAGMA foreign_key_check";
            await using var violations = await foreignKeys.ExecuteReaderAsync(cancellationToken);
            if (await violations.ReadAsync(cancellationToken))
                throw new InvalidDataException("SQLite foreign-key validation failed.");
        }

        if (!requireCurrentSchema) return;
        await using var modelContext = new ProjectBrainDbContext(LocalDatabase.Options(databasePath));
        var knownMigrations = modelContext.Database.GetMigrations().ToArray();
        await using var history = connection.CreateCommand();
        history.CommandText = "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId";
        var applied = new List<string>();
        await using var reader = await history.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            applied.Add(reader.GetString(0));
        if (!applied.SequenceEqual(knownMigrations, StringComparer.Ordinal))
            throw new InvalidDataException("Backup schema is not the current supported migration set.");
    }

    private async Task CopyDatabaseOnlineAsync(
        string sourcePath,
        string destinationPath,
        DatabaseRecoveryFaultPoint? destinationCreatedFaultPoint,
        DatabaseRecoveryFaultPoint? completedFaultPoint,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (File.Exists(destinationPath))
            throw new IOException("Database copy destination already exists.");
        await using var source = CreateConnection(sourcePath, SqliteOpenMode.ReadOnly);
        await using var destination = CreateConnection(destinationPath, SqliteOpenMode.ReadWriteCreate);
        await source.OpenAsync(cancellationToken);
        await destination.OpenAsync(cancellationToken);
        if (destinationCreatedFaultPoint.HasValue) Inject(destinationCreatedFaultPoint.Value);
        await Task.Run(() => source.BackupDatabase(destination), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (completedFaultPoint.HasValue) Inject(completedFaultPoint.Value);
    }

    private static async Task CheckpointAndCloseAsync(string path, CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection(path, SqliteOpenMode.ReadWrite);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        command.CommandTimeout = 1;
        await using var result = await command.ExecuteReaderAsync(cancellationToken);
        if (!await result.ReadAsync(cancellationToken) || result.GetInt32(0) != 0 ||
            (result.GetInt32(1) >= 0 && result.GetInt32(1) != result.GetInt32(2)))
            throw new IOException("SQLite WAL checkpoint did not complete; restore was not applied.");
    }

    private string ValidateBackupPath(string path, bool mustExist)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(fullPath), ".bak", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Database backup files must use the .bak extension.", nameof(path));
        if (PathsEqual(fullPath, databasePath))
            throw new ArgumentException("Backup path must differ from the active database.", nameof(path));
        if (mustExist && !File.Exists(fullPath))
            throw new FileNotFoundException("Backup file was not found.", fullPath);
        return fullPath;
    }

    private void EnsureSourceDatabaseExists()
    {
        if (!File.Exists(databasePath) || new FileInfo(databasePath).Length == 0)
            throw new FileNotFoundException("The active database was not found.", databasePath);
    }

    private void TryPruneAutomaticBackups()
    {
        try
        {
            var directory = Path.GetDirectoryName(databasePath);
            var fileName = Path.GetFileName(databasePath);
            if (directory is null || !Directory.Exists(directory)) return;
            var backups = Directory.EnumerateFiles(directory, fileName + ".pre-restore-*.bak")
                .Select(path => new FileInfo(path))
                .OrderByDescending(file => file.CreationTimeUtc)
                .ThenByDescending(file => file.Name, StringComparer.Ordinal)
                .Skip(AutomaticBackupRetention)
                .ToArray();
            foreach (var backup in backups)
                backup.Delete();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Retention cleanup must not turn a successfully committed restore into a reported failure.
        }
    }

    private static SqliteConnection CreateConnection(string path, SqliteOpenMode mode) => new(
        new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 30
        }.ToString());

    private static bool PathsEqual(string first, string second)
        => string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);

    private static void RejectReparsePoint(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Restore source cannot be a symbolic link or reparse point.");
    }

    private static void DeleteExactFileIfPresent(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private static void TryDeleteExactFile(string path)
    {
        try
        {
            DeleteExactFileIfPresent(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup must not hide the original operation or rollback failure.
        }
    }

    private static void DeleteDatabaseSidecars(string path)
    {
        DeleteExactFileIfPresent(path + "-wal");
        DeleteExactFileIfPresent(path + "-shm");
    }

    private static void TryDeleteDatabaseSidecars(string path)
    {
        TryDeleteExactFile(path + "-wal");
        TryDeleteExactFile(path + "-shm");
    }

    private void Inject(DatabaseRecoveryFaultPoint point) => injectFault?.Invoke(point);
}

internal enum DatabaseRecoveryFaultPoint
{
    BackupDestinationCreated,
    RestoreSafetyBackupCompleted,
    RestoreTemporaryDestinationCreated,
    BeforeActiveReplace,
    AfterActiveReplace
}
