using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class PersistenceSchemaTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    private static async Task<(SqliteConnection Connection, ProjectBrainDbContext Db)> OpenAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ProjectBrainDbContext>().UseSqlite(connection).Options;
        var db = new ProjectBrainDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return (connection, db);
    }

    private static ProjectRow Project(Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        Name = "Project",
        Description = "",
        Lifecycle = 0,
        CreatedAtUtc = Now,
        UpdatedAtUtc = Now
    };

    [Fact]
    public async Task Database_CreatesSchemaAndPersistsProject()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            db.Projects.Add(Project());
            await db.SaveChangesAsync();
            Assert.Equal(1, await db.Projects.CountAsync());
        }
    }

    [Fact]
    public async Task ForeignKey_RejectsOrphanTask()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            db.Tasks.Add(new TaskRow
            {
                Id = Guid.NewGuid(),
                ProjectId = Guid.NewGuid(),
                Title = "Orphan",
                Status = 0,
                Priority = 1,
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task CompositeForeignKey_RejectsCrossProjectMilestoneAssignment()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            var first = Project();
            var second = Project();
            var milestone = new MilestoneRow
            {
                Id = Guid.NewGuid(),
                ProjectId = second.Id,
                Title = "Other project",
                Status = 0,
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            };
            db.Projects.AddRange(first, second);
            db.Milestones.Add(milestone);
            await db.SaveChangesAsync();
            db.Tasks.Add(new TaskRow
            {
                Id = Guid.NewGuid(),
                ProjectId = first.Id,
                MilestoneId = milestone.Id,
                Title = "Cross-project",
                Status = 0,
                Priority = 1,
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task CheckConstraint_RejectsInvalidStatus()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            var project = Project();
            db.Projects.Add(project);
            await db.SaveChangesAsync();
            db.Tasks.Add(new TaskRow
            {
                Id = Guid.NewGuid(),
                ProjectId = project.Id,
                Title = "Task",
                Status = 999,
                Priority = 1,
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task DevelopmentPhase_RejectsInvalidValue()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            var project = Project();
            db.Projects.Add(project);
            await db.SaveChangesAsync();
            db.ProjectDevelopmentPhases.Add(new ProjectDevelopmentPhaseRow
            {
                ProjectId = project.Id,
                Phase = 999,
                UpdatedAtUtc = Now
            });

            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task DevelopmentPhase_EnforcesProjectOwnershipAndCascades()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            db.ProjectDevelopmentPhases.Add(new ProjectDevelopmentPhaseRow
            {
                ProjectId = Guid.NewGuid(),
                Phase = 0,
                UpdatedAtUtc = Now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();

            var project = Project();
            db.Projects.Add(project);
            db.ProjectDevelopmentPhases.Add(new ProjectDevelopmentPhaseRow
            {
                ProjectId = project.Id,
                Phase = 0,
                UpdatedAtUtc = Now
            });
            await db.SaveChangesAsync();

            db.Projects.Remove(project);
            await db.SaveChangesAsync();

            Assert.Empty(await db.ProjectDevelopmentPhases.AsNoTracking().ToListAsync());
        }
    }

    [Fact]
    public async Task Dependency_RejectsSelfReference()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            var project = Project();
            var task = new TaskRow
            {
                Id = Guid.NewGuid(),
                ProjectId = project.Id,
                Title = "Task",
                Status = 0,
                Priority = 1,
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            };
            db.Projects.Add(project);
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            db.TaskDependencies.Add(new TaskDependencyRow
            {
                ProjectId = project.Id,
                TaskId = task.Id,
                PrerequisiteId = task.Id
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task CheckConstraints_RejectMalformedTextAndTaskState()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            var project = Project();
            db.Projects.Add(project);
            await db.SaveChangesAsync();

            db.Knowledge.Add(new KnowledgeRow
            {
                Id = Guid.NewGuid(),
                ProjectId = project.Id,
                Title = "Title",
                Content = "   ",
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();

            db.Tasks.Add(new TaskRow
            {
                Id = Guid.NewGuid(),
                ProjectId = project.Id,
                Title = "Not blocked",
                Description = "",
                Status = 0,
                Priority = 1,
                BlockReason = "Invalid reason",
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();

            var oversized = Project();
            oversized.Description = new string('x', 2001);
            db.Projects.Add(oversized);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task CheckConstraint_RejectsNonPositiveRevision()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            var id = Guid.NewGuid();
            await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO projects
                    (Id, Name, Description, Lifecycle, CreatedAtUtc, UpdatedAtUtc, Revision)
                VALUES ({id}, {"Invalid revision"}, {""}, {0}, {Now}, {Now}, {0})
                """));
        }
    }

    [Fact]
    public async Task Dependency_RejectsCrossProjectReference()
    {
        var (connection, db) = await OpenAsync();
        await using (connection)
        await using (db)
        {
            var first = Project();
            var second = Project();
            var task = new TaskRow
            {
                Id = Guid.NewGuid(),
                ProjectId = first.Id,
                Title = "Task",
                Status = 0,
                Priority = 1,
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            };
            var prerequisite = new TaskRow
            {
                Id = Guid.NewGuid(),
                ProjectId = second.Id,
                Title = "Other",
                Status = 0,
                Priority = 1,
                CreatedAtUtc = Now,
                UpdatedAtUtc = Now
            };
            db.Projects.AddRange(first, second);
            db.Tasks.AddRange(task, prerequisite);
            await db.SaveChangesAsync();
            db.TaskDependencies.Add(new TaskDependencyRow
            {
                ProjectId = first.Id,
                TaskId = task.Id,
                PrerequisiteId = prerequisite.Id
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }
}
