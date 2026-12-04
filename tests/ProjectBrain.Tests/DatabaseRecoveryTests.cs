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
            await new SqliteProjectRepository(factory).AddAsync(project);
            var recovery = new LocalDatabaseRecoveryService(databasePath, new FixedTimeProvider(T0));

            var backup = await recovery.CreateBackupAsync(backupPath);
            Assert.Equal(Path.GetFullPath(backupPath), backup.BackupPath);
            Assert.True(backup.Length > 0);

            var store = new ProjectAggregateStore(factory);
            var current = await store.LoadAsync(project.Id);
            Assert.NotNull(current);
            current.Aggregate.UpdateDetails("After backup", now: T0.AddMinutes(1));
            await store.SaveAsync(current.Aggregate, current.Revision);
            Assert.Equal("After backup", (await store.LoadAsync(project.Id))!.Aggregate.Name);

            var restored = await recovery.RestoreAsync(backupPath);
            Assert.Equal(Path.GetFullPath(backupPath), restored.RestoredFromPath);
            Assert.True(File.Exists(restored.SafetyBackupPath));

            var restoredFactory = new ProjectBrainContextFactory(databasePath);
            var restoredProject = await new ProjectAggregateStore(restoredFactory).LoadAsync(project.Id);
            Assert.NotNull(restoredProject);
            Assert.Equal("Before backup", restoredProject.Aggregate.Name);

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
