using Microsoft.EntityFrameworkCore;
using ProjectBrain.Infrastructure.Persistence;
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
                Assert.Single(await db.Database.GetAppliedMigrationsAsync());
                Assert.True(await db.Database.CanConnectAsync());
            }
            await LocalDatabase.InitializeAsync(path);
            await using var reopened = new ProjectBrainDbContext(LocalDatabase.Options(path));
            Assert.Single(await reopened.Database.GetAppliedMigrationsAsync());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(root)) Directory.Delete(root, true);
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
                Id = Guid.NewGuid(), ProjectId = Guid.NewGuid(), Title = "Orphan",
                Description = "", Status = 0, Priority = 1,
                CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
