using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Creates a per-user local database; callers must await initialization before using it.</summary>
public static class LocalDatabase
{
    public static string DefaultPath
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(local))
                throw new InvalidOperationException("Local application data directory is unavailable.");
            return Path.Combine(local, "ProjectBrainLite", "projectbrain.db");
        }
    }

    public static DbContextOptions<ProjectBrainDbContext> Options(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var fullPath = Path.GetFullPath(databasePath);
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = true,
            DefaultTimeout = 30
        };
        return new DbContextOptionsBuilder<ProjectBrainDbContext>()
            .UseSqlite(builder.ToString(), sqlite => sqlite.CommandTimeout(30)).Options;
    }

    public static Task InitializeAsync(string databasePath, CancellationToken cancellationToken = default) =>
        InitializeAsync(databasePath, injectFault: null, cancellationToken);

    internal static async Task InitializeAsync(
        string databasePath,
        Action<DatabaseInitializationFaultPoint>? injectFault,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var fullPath = Path.GetFullPath(databasePath);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException("Database path must have a parent directory.", nameof(databasePath));
        Directory.CreateDirectory(directory);
        await using var initializationLock = await AcquireDatabaseLockAsync(fullPath, cancellationToken);
        var existingDatabase = File.Exists(fullPath) && new FileInfo(fullPath).Length > 0;

        // Never run EnsureCreated on production databases: migrations own the schema.
        await using var db = new ProjectBrainDbContext(Options(fullPath));
        await db.Database.OpenConnectionAsync(cancellationToken);
        var failed = false;
        try
        {
            // Avoid schema changes on an already corrupt database.
            await using (var check = db.Database.GetDbConnection().CreateCommand())
            {
                check.CommandText = "PRAGMA quick_check";
                var result = await check.ExecuteScalarAsync(cancellationToken);
                if (!string.Equals(
                    Convert.ToString(result, System.Globalization.CultureInfo.InvariantCulture),
                    "ok",
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("SQLite integrity check failed; database was not migrated.");
            }
            await using (var foreignKeys = db.Database.GetDbConnection().CreateCommand())
            {
                foreignKeys.CommandText = "PRAGMA foreign_key_check";
                await using var violations = await foreignKeys.ExecuteReaderAsync(cancellationToken);
                if (await violations.ReadAsync(cancellationToken))
                    throw new InvalidOperationException("SQLite foreign-key check failed; database was not migrated.");
            }

            var pending = await db.Database.GetPendingMigrationsAsync(cancellationToken);
            if (existingDatabase && pending.Any())
            {
                // SQLite online backup captures committed state even when WAL is enabled.
                // Fail closed: never migrate if the pre-migration backup cannot be created.
                var backupPath = fullPath + ".pre-migration-" +
                    DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff", System.Globalization.CultureInfo.InvariantCulture) +
                    "-" + Guid.NewGuid().ToString("N") + ".bak";
                var source = (SqliteConnection)db.Database.GetDbConnection();
                await using (var backup = new SqliteConnection(new SqliteConnectionStringBuilder
                {
                    DataSource = backupPath,
                    Mode = SqliteOpenMode.ReadWriteCreate,
                    ForeignKeys = true,
                    Pooling = false
                }.ToString()))
                {
                    try
                    {
                        await backup.OpenAsync(cancellationToken);
                        injectFault?.Invoke(DatabaseInitializationFaultPoint.PreMigrationBackupDestinationCreated);
                        source.BackupDatabase(backup);
                        injectFault?.Invoke(DatabaseInitializationFaultPoint.AfterPreMigrationBackup);
                    }
                    catch
                    {
                        await backup.DisposeAsync();
                        TryDeleteDatabaseArtifacts(backupPath);
                        throw;
                    }
                }
                TryDeleteFile(backupPath + "-wal");
                TryDeleteFile(backupPath + "-shm");
            }

            // Versioned migrations; never use EnsureCreated on production data.
            await db.Database.MigrateAsync(cancellationToken);

            await using var journal = db.Database.GetDbConnection().CreateCommand();
            journal.CommandText = "PRAGMA journal_mode=WAL";
            await journal.ExecuteScalarAsync(cancellationToken);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
            if (failed && db.Database.GetDbConnection() is SqliteConnection connection)
                SqliteConnection.ClearPool(connection);
        }
    }

    internal static async Task<FileStream> AcquireDatabaseLockAsync(
        string databasePath,
        CancellationToken cancellationToken)
    {
        var lockPath = databasePath + ".initialize.lock";
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return new FileStream(
                    lockPath,
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    bufferSize: 1,
                    FileOptions.Asynchronous);
            }
            catch (IOException) when (elapsed.Elapsed < TimeSpan.FromSeconds(30))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
            }
            catch (IOException exception)
            {
                throw new TimeoutException(
                    "Timed out waiting for another database operation to finish.",
                    exception);
            }
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Preserve the original initialization failure.
        }
    }

    private static void TryDeleteDatabaseArtifacts(string path)
    {
        TryDeleteFile(path);
        TryDeleteFile(path + "-wal");
        TryDeleteFile(path + "-shm");
    }
}

internal enum DatabaseInitializationFaultPoint
{
    PreMigrationBackupDestinationCreated,
    AfterPreMigrationBackup
}
