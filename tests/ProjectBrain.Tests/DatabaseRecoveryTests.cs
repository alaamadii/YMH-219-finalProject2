using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class DatabaseRecoveryTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task BackupModifyRestore_RestoresValidatedSnapshotAndKeepsSafetyBackup()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var backupPath = Path.Combine(root, "manual-backup.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var factory = new ProjectBrainContextFactory(databasePath);
            var project = SoftwareProject.Create("Before backup", now: T0);
            var independent = SoftwareProject.Create("Independent project", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            await new SqliteProjectRepository(factory).AddAsync(independent);
            var recovery = new LocalDatabaseRecoveryService(databasePath, new FixedTimeProvider(T0));

            var backup = await recovery.CreateBackupAsync(backupPath);
            Assert.Equal(Path.GetFullPath(backupPath), backup.BackupPath);
            Assert.True(backup.Length > 0);
            Assert.False(File.Exists(backupPath + "-wal"));
            Assert.False(File.Exists(backupPath + "-shm"));

            var store = new ProjectAggregateStore(factory);
            var current = await store.LoadAsync(project.Id);
            Assert.NotNull(current);
            current.Aggregate.UpdateDetails("After backup", now: T0.AddMinutes(1));
            await store.SaveAsync(current.Aggregate, current.Revision);
            Assert.Equal("After backup", (await store.LoadAsync(project.Id))!.Aggregate.Name);

            var restored = await recovery.RestoreAsync(backupPath);
            Assert.Equal(Path.GetFullPath(backupPath), restored.RestoredFromPath);
            Assert.True(File.Exists(restored.SafetyBackupPath));
            Assert.Empty(Directory.GetFiles(root, "projectbrain.db.restore-*"));

            var restoredFactory = new ProjectBrainContextFactory(databasePath);
            var restoredProject = await new ProjectAggregateStore(restoredFactory).LoadAsync(project.Id);
            Assert.NotNull(restoredProject);
            Assert.Equal("Before backup", restoredProject.Aggregate.Name);
            Assert.Equal("Independent project", (await new ProjectAggregateStore(restoredFactory)
                .LoadAsync(independent.Id))!.Aggregate.Name);

            await using var safety = new ProjectBrainDbContext(LocalDatabase.Options(restored.SafetyBackupPath));
            Assert.Equal("After backup", (await safety.Projects.AsNoTracking()
                .SingleAsync(row => row.Id == project.Id)).Name);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Backup_SimulatedWriteFailureRemovesPartialFileAndPreservesActiveDatabase()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var backupPath = Path.Combine(root, "failed.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var factory = new ProjectBrainContextFactory(databasePath);
            var project = SoftwareProject.Create("Preserved", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            var recovery = new LocalDatabaseRecoveryService(databasePath, null, point =>
            {
                if (point == DatabaseRecoveryFaultPoint.BackupDestinationCreated)
                    throw new IOException("Simulated disk-full write failure.");
            });

            await Assert.ThrowsAsync<IOException>(() => recovery.CreateBackupAsync(backupPath));

            Assert.False(File.Exists(backupPath));
            Assert.Equal("Preserved", (await new ProjectAggregateStore(factory)
                .LoadAsync(project.Id))!.Aggregate.Name);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Theory]
    [InlineData((int)DatabaseRecoveryFaultPoint.RestoreSafetyBackupCompleted)]
    [InlineData((int)DatabaseRecoveryFaultPoint.RestoreTemporaryDestinationCreated)]
    [InlineData((int)DatabaseRecoveryFaultPoint.BeforeActiveReplace)]
    [InlineData((int)DatabaseRecoveryFaultPoint.AfterActiveReplace)]
    public async Task Restore_InterruptedAtCriticalStagesRollsBackAndCleansArtifacts(
        int faultPointValue)
    {
        var faultPoint = (DatabaseRecoveryFaultPoint)faultPointValue;
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var backupPath = Path.Combine(root, "snapshot.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var factory = new ProjectBrainContextFactory(databasePath);
            var project = SoftwareProject.Create("Snapshot", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            await new LocalDatabaseRecoveryService(databasePath).CreateBackupAsync(backupPath);
            var store = new ProjectAggregateStore(factory);
            var current = await store.LoadAsync(project.Id);
            Assert.NotNull(current);
            current.Aggregate.UpdateDetails("Active must survive", now: T0.AddMinutes(1));
            await store.SaveAsync(current.Aggregate, current.Revision);
            var recovery = new LocalDatabaseRecoveryService(databasePath, null, point =>
            {
                if (point == faultPoint) throw new IOException("Simulated interrupted restore.");
            });

            await Assert.ThrowsAsync<IOException>(() => recovery.RestoreAsync(backupPath));

            Assert.Equal("Active must survive", (await new ProjectAggregateStore(factory)
                .LoadAsync(project.Id))!.Aggregate.Name);
            var restoreArtifacts = Directory.GetFiles(root, "projectbrain.db.restore-*");
            Assert.True(restoreArtifacts.Length == 0, string.Join(Environment.NewLine, restoreArtifacts));
            Assert.Empty(Directory.GetFiles(root, "projectbrain.db.pre-restore-*.bak"));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Restore_PrunesAutomaticSafetyBackupsToRetentionLimit()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var backupPath = Path.Combine(root, "snapshot.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var factory = new ProjectBrainContextFactory(databasePath);
            await new SqliteProjectRepository(factory).AddAsync(
                SoftwareProject.Create("Retention", now: T0));
            var recovery = new LocalDatabaseRecoveryService(databasePath, new FixedTimeProvider(T0));
            await recovery.CreateBackupAsync(backupPath);

            for (var index = 0; index < 7; index++)
                await recovery.RestoreAsync(backupPath);

            var retained = Directory.GetFiles(root, "projectbrain.db.pre-restore-*.bak");
            Assert.Equal(5, retained.Length);
            foreach (var path in retained)
            {
                await using var db = new ProjectBrainDbContext(LocalDatabase.Options(path));
                Assert.True(await db.Database.CanConnectAsync());
                Assert.Equal(11, (await db.Database.GetAppliedMigrationsAsync()).Count());
            }
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Backup_WaitingForDatabaseLockCanBeCancelledWithoutMutation()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var backupPath = Path.Combine(root, "cancelled.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            await using var heldLock = await LocalDatabase.AcquireDatabaseLockAsync(
                databasePath, CancellationToken.None);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new LocalDatabaseRecoveryService(databasePath)
                    .CreateBackupAsync(backupPath, cancellation.Token));

            Assert.False(File.Exists(backupPath));
            await using var db = new ProjectBrainDbContext(LocalDatabase.Options(databasePath));
            Assert.True(await db.Database.CanConnectAsync());
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Backup_InaccessibleParentPathFailsWithoutChangingActiveDatabase()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var blocker = Path.Combine(root, "not-a-directory");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var factory = new ProjectBrainContextFactory(databasePath);
            var project = SoftwareProject.Create("Preserved", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            await File.WriteAllTextAsync(blocker, "block");

            await Assert.ThrowsAnyAsync<IOException>(() =>
                new LocalDatabaseRecoveryService(databasePath).CreateBackupAsync(
                    Path.Combine(blocker, "backup.bak")));

            Assert.Equal("block", await File.ReadAllTextAsync(blocker));
            Assert.Equal("Preserved", (await new ProjectAggregateStore(factory)
                .LoadAsync(project.Id))!.Aggregate.Name);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Restore_RejectsCorruptOrStaleSchemaWithoutChangingActiveDatabase()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var corruptPath = Path.Combine(root, "corrupt.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var project = SoftwareProject.Create("Preserved", now: T0);
            var factory = new ProjectBrainContextFactory(databasePath);
            await new SqliteProjectRepository(factory).AddAsync(project);
            await File.WriteAllTextAsync(corruptPath, "not sqlite");
            var recovery = new LocalDatabaseRecoveryService(databasePath);

            await Assert.ThrowsAnyAsync<Exception>(() => recovery.RestoreAsync(corruptPath));
            Assert.Empty(Directory.GetFiles(root, "*.pre-restore-*.bak"));
            Assert.Equal("Preserved", (await new ProjectAggregateStore(factory)
                .LoadAsync(project.Id))!.Aggregate.Name);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Backup_RejectsOverwriteWrongExtensionAndActiveDatabasePath()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var existingPath = Path.Combine(root, "existing.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            await File.WriteAllTextAsync(existingPath, "keep");
            var recovery = new LocalDatabaseRecoveryService(databasePath);

            await Assert.ThrowsAsync<IOException>(() => recovery.CreateBackupAsync(existingPath));
            await Assert.ThrowsAsync<ArgumentException>(() => recovery.CreateBackupAsync(
                Path.Combine(root, "backup.sqlite")));
            await Assert.ThrowsAsync<ArgumentException>(() => recovery.RestoreAsync(databasePath));
            Assert.Equal("keep", await File.ReadAllTextAsync(existingPath));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Restore_RejectsBackupWithForeignKeyViolation()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var backupPath = Path.Combine(root, "orphan.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var factory = new ProjectBrainContextFactory(databasePath);
            var project = SoftwareProject.Create("Preserved", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            var recovery = new LocalDatabaseRecoveryService(databasePath);
            await recovery.CreateBackupAsync(backupPath);

            await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = backupPath,
                ForeignKeys = false,
                Pooling = false
            }.ToString()))
            {
                await connection.OpenAsync();
                await using var delete = connection.CreateCommand();
                delete.CommandText = "DELETE FROM projects";
                await delete.ExecuteNonQueryAsync();
            }

            await Assert.ThrowsAsync<InvalidDataException>(() => recovery.RestoreAsync(backupPath));
            Assert.Equal("Preserved", (await new ProjectAggregateStore(factory)
                .LoadAsync(project.Id))!.Aggregate.Name);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Backup_DestinationCreatedDuringCopyIsNeverOverwritten()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var backupPath = Path.Combine(root, "concurrent.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var recovery = new LocalDatabaseRecoveryService(databasePath, null, point =>
            {
                if (point == DatabaseRecoveryFaultPoint.BackupDestinationCreated)
                    File.WriteAllText(backupPath, "other writer");
            });

            await Assert.ThrowsAsync<IOException>(() => recovery.CreateBackupAsync(backupPath));
            Assert.Equal("other writer", await File.ReadAllTextAsync(backupPath));
            Assert.Empty(Directory.GetFiles(root, "*.partial-*"));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Restore_RejectsBusyWalCheckpointAndPreservesActiveDatabase()
    {
        var root = CreateTemporaryDirectory();
        var databasePath = Path.Combine(root, "projectbrain.db");
        var backupPath = Path.Combine(root, "snapshot.bak");
        try
        {
            await LocalDatabase.InitializeAsync(databasePath);
            var factory = new ProjectBrainContextFactory(databasePath);
            var project = SoftwareProject.Create("Before backup", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(project);
            var recovery = new LocalDatabaseRecoveryService(databasePath);
            await recovery.CreateBackupAsync(backupPath);

            await using var readerConnection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Pooling = false,
                ForeignKeys = true
            }.ToString());
            await readerConnection.OpenAsync();
            await using var transaction = readerConnection.BeginTransaction(
                System.Data.IsolationLevel.Serializable, deferred: true);
            await using (var read = readerConnection.CreateCommand())
            {
                read.Transaction = transaction;
                read.CommandText = "SELECT COUNT(*) FROM projects";
                Assert.Equal(1L, (long)(await read.ExecuteScalarAsync())!);
            }

            var current = (await new ProjectAggregateStore(factory).LoadAsync(project.Id))!;
            current.Aggregate.UpdateDetails("Active must survive", now: T0.AddMinutes(1));
            await new ProjectAggregateStore(factory).SaveAsync(current.Aggregate, current.Revision);

            var checkpointFailure = await Assert.ThrowsAsync<IOException>(() =>
                recovery.RestoreAsync(backupPath));
            Assert.Contains("checkpoint", checkpointFailure.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(databasePath + "-wal"));
            await transaction.RollbackAsync();
            Assert.Equal("Active must survive", (await new ProjectAggregateStore(factory)
                .LoadAsync(project.Id))!.Aggregate.Name);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Restore_RejectsOpenWindowsFileAndCanRetryAfterRelease()
    {
        if (!OperatingSystem.IsWindows()) return;
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "projectbrain.db");
        var backup = Path.Combine(root, "copy.bak");
        try
        {
            await LocalDatabase.InitializeAsync(path);
            var recovery = new LocalDatabaseRecoveryService(path);
            await recovery.CreateBackupAsync(backup);
            var factory = new ProjectBrainContextFactory(path);
            var item = SoftwareProject.Create("Unbacked change", now: T0);
            await new SqliteProjectRepository(factory).AddAsync(item);
            await using (var other = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var error = await Assert.ThrowsAsync<IOException>(() => recovery.RestoreAsync(backup));
                Assert.Contains("close", error.Message, StringComparison.OrdinalIgnoreCase);
                Assert.NotNull(await new ProjectAggregateStore(factory).LoadAsync(item.Id));
            }
            await recovery.RestoreAsync(backup);
            Assert.Null(await new ProjectAggregateStore(factory).LoadAsync(item.Id));
        }
        finally { Cleanup(root); }
    }

    private static string CreateTemporaryDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-recovery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static void Cleanup(string root)
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
