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

    public LocalDatabaseRecoveryService(string databasePath, TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        this.databasePath = Path.GetFullPath(databasePath);
        this.timeProvider = timeProvider ?? TimeProvider.System;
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
        await using var operationLock = await LocalDatabase.AcquireDatabaseLockAsync(databasePath, cancellationToken);
        EnsureSourceDatabaseExists();

        try
        {
            await CopyDatabaseOnlineAsync(databasePath, backupPath, cancellationToken);
            await ValidateDatabaseAsync(backupPath, requireCurrentSchema: true, cancellationToken);
            var file = new FileInfo(backupPath);
            return new DatabaseBackupResult(backupPath, timeProvider.GetUtcNow(), file.Length);
        }
        catch
        {
            DeleteExactFileIfPresent(backupPath);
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

        await using (var operationLock = await LocalDatabase.AcquireDatabaseLockAsync(databasePath, cancellationToken))
        {
            EnsureSourceDatabaseExists();
            try
            {
                await CopyDatabaseOnlineAsync(databasePath, safetyBackupPath, cancellationToken);
                await ValidateDatabaseAsync(safetyBackupPath, requireCurrentSchema: true, cancellationToken);
                await CopyDatabaseOnlineAsync(sourceBackupPath, temporaryPath, cancellationToken);
                await ValidateDatabaseAsync(temporaryPath, requireCurrentSchema: true, cancellationToken);

                await CheckpointAndCloseAsync(databasePath, cancellationToken);
                SqliteConnection.ClearAllPools();
                DeleteExactFileIfPresent(databasePath + "-wal");
                DeleteExactFileIfPresent(databasePath + "-shm");
                File.Replace(temporaryPath, databasePath, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            catch
            {
                DeleteExactFileIfPresent(temporaryPath);
                throw;
            }
        }

        await ValidateDatabaseAsync(databasePath, requireCurrentSchema: true, cancellationToken);
        PruneAutomaticBackups();
        return new DatabaseRestoreResult(sourceBackupPath, safetyBackupPath, restoredAtUtc);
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

    private static async Task CopyDatabaseOnlineAsync(
        string sourcePath,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (File.Exists(destinationPath))
            throw new IOException("Database copy destination already exists.");
        await using var source = CreateConnection(sourcePath, SqliteOpenMode.ReadOnly);
        await using var destination = CreateConnection(destinationPath, SqliteOpenMode.ReadWriteCreate);
        await source.OpenAsync(cancellationToken);
        await destination.OpenAsync(cancellationToken);
        await Task.Run(() => source.BackupDatabase(destination), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private static async Task CheckpointAndCloseAsync(string path, CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection(path, SqliteOpenMode.ReadWrite);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        await command.ExecuteNonQueryAsync(cancellationToken);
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

    private void PruneAutomaticBackups()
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
}
