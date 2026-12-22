using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ProjectBrain.Infrastructure.Persistence;
using ProjectBrain.Infrastructure.Persistence.Migrations;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class DatabaseInitializationTests
{
    [Fact]
    public async Task Initialize_CreatesVersionedSchemaAndIsIdempotent()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "projectbrain.db");
        try
        {
            await LocalDatabase.InitializeAsync(path);
            await using (var db = new ProjectBrainDbContext(LocalDatabase.Options(path)))
            {
                Assert.Empty(await db.Database.GetPendingMigrationsAsync());
                Assert.Equal(11, (await db.Database.GetAppliedMigrationsAsync()).Count());
                Assert.False(db.Database.HasPendingModelChanges());
                Assert.True(await db.Database.CanConnectAsync());
            }
            await LocalDatabase.InitializeAsync(path);
            await using var reopened = new ProjectBrainDbContext(LocalDatabase.Options(path));
            Assert.Equal(11, (await reopened.Database.GetAppliedMigrationsAsync()).Count());
            await reopened.Database.OpenConnectionAsync();
            await using var journal = reopened.Database.GetDbConnection().CreateCommand();
            journal.CommandText = "PRAGMA journal_mode";
            Assert.Equal(
                "wal",
                Convert.ToString(
                    await journal.ExecuteScalarAsync(),
                    System.Globalization.CultureInfo.InvariantCulture));
            var connectionSettings = new SqliteConnectionStringBuilder(
                reopened.Database.GetConnectionString());
            Assert.Equal(30, connectionSettings.DefaultTimeout);
            Assert.Equal(30, reopened.Database.GetCommandTimeout());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Initialize_ConcurrentCallersSerializeSafely()
    {
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "projectbrain.db");
        try
        {
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => LocalDatabase.InitializeAsync(path)));
            await using var db = new ProjectBrainDbContext(LocalDatabase.Options(path));
            Assert.Equal(11, (await db.Database.GetAppliedMigrationsAsync()).Count());
            Assert.True(await db.Database.CanConnectAsync());
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Initialization_EnforcesForeignKeys()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "projectbrain.db");
        try
        {
            await LocalDatabase.InitializeAsync(path);
            await using var db = new ProjectBrainDbContext(LocalDatabase.Options(path));
            db.Tasks.Add(new TaskRow
            {
                Id = Guid.NewGuid(),
                ProjectId = Guid.NewGuid(),
                Title = "Orphan",
                Description = "",
                Status = 0,
                Priority = 1,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Initialize_RejectsExistingForeignKeyViolationBeforeMigration()
    {
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "projectbrain.db");
        try
        {
            await LocalDatabase.InitializeAsync(path);
            var project = ProjectBrain.Domain.Projects.SoftwareProject.Create("Orphan parent");
            await new SqliteProjectRepository(new ProjectBrainContextFactory(path)).AddAsync(project);
            await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                ForeignKeys = false,
                Pooling = false
            }.ToString()))
            {
                await connection.OpenAsync();
                await using var delete = connection.CreateCommand();
                delete.CommandText = "DELETE FROM projects";
                await delete.ExecuteNonQueryAsync();
            }

            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                LocalDatabase.InitializeAsync(path));
            Assert.Contains("foreign-key", failure.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(Directory.GetFiles(root, "*.pre-migration-*.bak"));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Initialize_UpgradesInitialSchemaWithBackupAndPreservesData()
    {
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "projectbrain.db");
        var projectId = Guid.NewGuid();
        var milestoneId = Guid.NewGuid();
        var knowledgeId = Guid.NewGuid();
        var decisionId = Guid.NewGuid();
        try
        {
            await CreateInitialSchemaDatabaseAsync(path);
            await using (var legacy = new ProjectBrainDbContext(LocalDatabase.Options(path)))
            {
                await legacy.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO projects (Id, Name, Description, Lifecycle, CreatedAtUtc, UpdatedAtUtc)
                    VALUES ({projectId}, {"Existing"}, {"Preserve me"}, {0}, {UtcNow}, {UtcNow});
                    INSERT INTO milestones
                        (Id, ProjectId, Title, Description, Status, DueAtUtc, CreatedAtUtc, UpdatedAtUtc)
                    VALUES
                        ({milestoneId}, {projectId}, {"Legacy milestone"}, {"Preserve milestone"}, {0}, NULL, {UtcNow}, {UtcNow});
                    INSERT INTO knowledge
                        (Id, ProjectId, Title, Content, CreatedAtUtc, UpdatedAtUtc)
                    VALUES
                        ({knowledgeId}, {projectId}, {"Legacy knowledge"}, {"Preserve knowledge"}, {UtcNow}, {UtcNow});
                    INSERT INTO decisions
                        (Id, ProjectId, Title, Context, Rationale, Alternatives, Consequences, Status, CreatedAtUtc, UpdatedAtUtc)
                    VALUES
                        ({decisionId}, {projectId}, {"Legacy decision"}, {"Context"}, {"Rationale"}, {""}, {""}, {0}, {UtcNow}, {UtcNow})
                    """);
            }

            await LocalDatabase.InitializeAsync(path);

            await using var upgraded = new ProjectBrainDbContext(LocalDatabase.Options(path));
            var row = await upgraded.Projects.AsNoTracking().SingleAsync(p => p.Id == projectId);
            Assert.Equal("Existing", row.Name);
            Assert.Equal("Preserve me", row.Description);
            Assert.Equal(1, row.Revision);
            var milestone = await upgraded.Milestones.AsNoTracking().SingleAsync(m => m.Id == milestoneId);
            Assert.Equal("Preserve milestone", milestone.Description);
            Assert.Equal(1, milestone.Revision);
            Assert.Null(milestone.ArchivedAtUtcTicks);
            var knowledge = await upgraded.Knowledge.AsNoTracking().SingleAsync(k => k.Id == knowledgeId);
            Assert.Equal("Preserve knowledge", knowledge.Content);
            Assert.Equal(1, knowledge.Revision);
            Assert.Null(knowledge.ArchivedAtUtcTicks);
            var decision = await upgraded.Decisions.AsNoTracking().SingleAsync(d => d.Id == decisionId);
            Assert.Equal("Rationale", decision.Rationale);
            Assert.Equal(1, decision.Revision);
            Assert.Null(decision.ArchivedAtUtcTicks);
            Assert.Equal(11, (await upgraded.Database.GetAppliedMigrationsAsync()).Count());
            var phase = await upgraded.ProjectDevelopmentPhases.AsNoTracking()
                .SingleAsync(item => item.ProjectId == projectId);
            Assert.Equal(0, phase.Phase);
            Assert.Equal(UtcNow, phase.UpdatedAtUtc);
            Assert.Equal(1, phase.Revision);
            Assert.Empty(await upgraded.ActivityEvents.AsNoTracking().ToListAsync());
            Assert.Empty(await upgraded.KnowledgeTags.AsNoTracking().ToListAsync());

            var backupPath = Assert.Single(Directory.GetFiles(root, "*.pre-migration-*.bak"));
            await using var backup = new SqliteConnection($"Data Source={backupPath};Mode=ReadOnly");
            await backup.OpenAsync();
            await using var count = backup.CreateCommand();
            count.CommandText = "SELECT COUNT(*) FROM projects WHERE Id = $id";
            count.Parameters.AddWithValue("$id", projectId.ToString().ToUpperInvariant());
            Assert.Equal(1L, (long)(await count.ExecuteScalarAsync())!);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Initialize_UpgradesSixMigrationSchemaAndBackfillsProjectPhase()
    {
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "projectbrain.db");
        var projectId = Guid.NewGuid();
        try
        {
            await using (var previous = new ProjectBrainDbContext(LocalDatabase.Options(path)))
            {
                var migrator = previous.GetService<IMigrator>();
                await migrator.MigrateAsync("20261205125549_AddContentSoftArchive");
                await previous.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO projects
                        (Id, Name, Description, Lifecycle, CreatedAtUtc, UpdatedAtUtc, Revision)
                    VALUES
                        ({projectId}, {"Existing six-migration project"}, {"Preserve"}, {0},
                         {UtcNow}, {UtcNow}, {1})
                    """);
            }

            await LocalDatabase.InitializeAsync(path);

            await using var upgraded = new ProjectBrainDbContext(LocalDatabase.Options(path));
            Assert.Equal(11, (await upgraded.Database.GetAppliedMigrationsAsync()).Count());
            var project = await upgraded.Projects.AsNoTracking().SingleAsync(item => item.Id == projectId);
            Assert.Equal("Existing six-migration project", project.Name);
            Assert.Null(project.SetupJson);
            var setup = await new SqliteProjectRepository(new ProjectBrainContextFactory(path)).LoadSetupAsync(projectId);
            Assert.Equal("Preserve", setup.Value.Description);
            Assert.Equal(new ProjectBrain.Application.Projects.ProjectDetails(), setup.Value.Details);
            var phase = await upgraded.ProjectDevelopmentPhases.AsNoTracking()
                .SingleAsync(item => item.ProjectId == projectId);
            Assert.Equal(0, phase.Phase);
            Assert.Equal(UtcNow, phase.UpdatedAtUtc);
            Assert.Equal(1, phase.Revision);
            Assert.Single(Directory.GetFiles(root, "*.pre-migration-*.bak"));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Initialize_InvalidLegacyRowsFailClosedAndLeaveRecoverableBackup()
    {
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "projectbrain.db");
        var projectId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        try
        {
            await CreateInitialSchemaDatabaseAsync(path);
            await using (var legacy = new ProjectBrainDbContext(LocalDatabase.Options(path)))
            {
                await legacy.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO projects (Id, Name, Description, Lifecycle, CreatedAtUtc, UpdatedAtUtc)
                    VALUES ({projectId}, {"Existing"}, {""}, {0}, {UtcNow}, {UtcNow});
                    INSERT INTO tasks
                        (Id, ProjectId, MilestoneId, Title, Description, Status, Priority,
                         BlockReason, DueAtUtc, CreatedAtUtc, UpdatedAtUtc)
                    VALUES
                        ({taskId}, {projectId}, NULL, {"Malformed"}, {""}, {0}, {1},
                         {"Reason on a non-blocked task"}, NULL, {UtcNow}, {UtcNow});
                    """);
            }

            await Assert.ThrowsAnyAsync<Exception>(() => LocalDatabase.InitializeAsync(path));
            Assert.Single(Directory.GetFiles(root, "*.pre-migration-*.bak"));

            await using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
            await connection.OpenAsync();
            await using var history = connection.CreateCommand();
            history.CommandText = "SELECT COUNT(*) FROM __EFMigrationsHistory";
            Assert.Equal(1L, (long)(await history.ExecuteScalarAsync())!);
            await using var task = connection.CreateCommand();
            task.CommandText = "SELECT BlockReason FROM tasks WHERE Id = $id";
            task.Parameters.AddWithValue("$id", taskId.ToString().ToUpperInvariant());
            Assert.Equal("Reason on a non-blocked task", await task.ExecuteScalarAsync());
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Initialize_CorruptDatabaseIsRejectedWithoutReplacement()
    {
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "projectbrain.db");
        var original = "not a sqlite database"u8.ToArray();
        try
        {
            await File.WriteAllBytesAsync(path, original);
            await Assert.ThrowsAnyAsync<Exception>(() => LocalDatabase.InitializeAsync(path));
            Assert.Equal(original, await File.ReadAllBytesAsync(path));
            Assert.Empty(Directory.GetFiles(root, "*.bak"));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Theory]
    [InlineData((int)DatabaseInitializationFaultPoint.PreMigrationBackupDestinationCreated)]
    [InlineData((int)DatabaseInitializationFaultPoint.AfterPreMigrationBackup)]
    public async Task Initialize_SimulatedBackupFaultPreservesLegacyDatabaseAndCleansBackup(
        int faultPointValue)
    {
        var faultPoint = (DatabaseInitializationFaultPoint)faultPointValue;
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "projectbrain.db");
        var projectId = Guid.NewGuid();
        try
        {
            await CreateInitialSchemaDatabaseAsync(path);
            await using (var legacy = new ProjectBrainDbContext(LocalDatabase.Options(path)))
            {
                await legacy.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO projects (Id, Name, Description, Lifecycle, CreatedAtUtc, UpdatedAtUtc)
                    VALUES ({projectId}, {"Preserved legacy"}, {""}, {0}, {UtcNow}, {UtcNow})
                    """);
            }

            await Assert.ThrowsAsync<IOException>(() => LocalDatabase.InitializeAsync(
                path,
                point =>
                {
                    if (point == faultPoint)
                        throw new IOException("Simulated disk-full or interruption failure.");
                }));

            Assert.Empty(Directory.GetFiles(root, "*.pre-migration-*"));
            await using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
            await connection.OpenAsync();
            await using var history = connection.CreateCommand();
            history.CommandText = "SELECT COUNT(*) FROM __EFMigrationsHistory";
            Assert.Equal(1L, (long)(await history.ExecuteScalarAsync())!);
            await using var project = connection.CreateCommand();
            project.CommandText = "SELECT Name FROM projects WHERE Id = $id";
            project.Parameters.AddWithValue("$id", projectId.ToString().ToUpperInvariant());
            Assert.Equal("Preserved legacy", await project.ExecuteScalarAsync());
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Initialize_PathBelowExistingFileFailsWithoutChangingBlocker()
    {
        var root = CreateTemporaryDirectory();
        var blocker = Path.Combine(root, "not-a-directory");
        try
        {
            await File.WriteAllTextAsync(blocker, "preserve");

            await Assert.ThrowsAnyAsync<IOException>(() =>
                LocalDatabase.InitializeAsync(Path.Combine(blocker, "projectbrain.db")));

            Assert.Equal("preserve", await File.ReadAllTextAsync(blocker));
            Assert.Single(Directory.GetFiles(root));
        }
        finally
        {
            Cleanup(root);
        }
    }

    private static readonly DateTimeOffset UtcNow =
        new(2026, 11, 5, 6, 0, 0, TimeSpan.Zero);

    private static string CreateTemporaryDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static async Task CreateInitialSchemaDatabaseAsync(string path)
    {
        await using var db = new ProjectBrainDbContext(LocalDatabase.Options(path));
        var sqlGenerator = db.GetService<IMigrationsSqlGenerator>();
        var history = db.GetService<IHistoryRepository>();
        var migration = new InitialSchema();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync(history.GetCreateIfNotExistsScript());
        foreach (var command in sqlGenerator.Generate(migration.UpOperations, db.Model))
            await db.Database.ExecuteSqlRawAsync(command.CommandText);
        await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(
            new HistoryRow("202611030001_InitialSchema", "10.0.0")));
        await transaction.CommitAsync();
    }

    private static void Cleanup(string root)
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
