using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProjectBrain.Infrastructure.Persistence.Migrations;

/// <summary>Initial versioned schema. All SQL identifiers are static and reviewed.</summary>
[DbContext(typeof(ProjectBrainDbContext))]
[Migration("202611030001_InitialSchema")]
public sealed class InitialSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE projects (
                Id TEXT NOT NULL PRIMARY KEY,
                Name TEXT NOT NULL CHECK(length(trim(Name)) BETWEEN 1 AND 120),
                Description TEXT NOT NULL,
                Lifecycle INTEGER NOT NULL CHECK(Lifecycle BETWEEN 0 AND 4),
                CreatedAtUtc TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL
            );
            """);
        migrationBuilder.Sql("""
            CREATE TABLE milestones (
                Id TEXT NOT NULL PRIMARY KEY,
                ProjectId TEXT NOT NULL,
                Title TEXT NOT NULL CHECK(length(trim(Title)) BETWEEN 1 AND 120),
                Description TEXT NOT NULL,
                Status INTEGER NOT NULL CHECK(Status BETWEEN 0 AND 2),
                DueAtUtc TEXT NULL,
                CreatedAtUtc TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL,
                CONSTRAINT AK_milestones_ProjectId_Id UNIQUE(ProjectId, Id),
                FOREIGN KEY(ProjectId) REFERENCES projects(Id) ON DELETE CASCADE
            );
            """);
        migrationBuilder.Sql("""
            CREATE TABLE tasks (
                Id TEXT NOT NULL PRIMARY KEY,
                ProjectId TEXT NOT NULL,
                MilestoneId TEXT NULL,
                Title TEXT NOT NULL CHECK(length(trim(Title)) BETWEEN 1 AND 160),
                Description TEXT NOT NULL,
                Status INTEGER NOT NULL CHECK(Status BETWEEN 0 AND 4),
                Priority INTEGER NOT NULL CHECK(Priority BETWEEN 0 AND 3),
                BlockReason TEXT NULL,
                DueAtUtc TEXT NULL,
                CreatedAtUtc TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL,
                CONSTRAINT AK_tasks_ProjectId_Id UNIQUE(ProjectId, Id),
                CONSTRAINT ck_task_block CHECK(Status <> 2 OR (BlockReason IS NOT NULL AND length(trim(BlockReason)) > 0)),
                FOREIGN KEY(ProjectId) REFERENCES projects(Id) ON DELETE CASCADE,
                FOREIGN KEY(ProjectId, MilestoneId) REFERENCES milestones(ProjectId, Id) ON DELETE RESTRICT
            );
            """);
        migrationBuilder.Sql("""
            CREATE TABLE task_dependencies (
                ProjectId TEXT NOT NULL,
                TaskId TEXT NOT NULL,
                PrerequisiteId TEXT NOT NULL,
                PRIMARY KEY(ProjectId, TaskId, PrerequisiteId),
                CONSTRAINT ck_no_self_dependency CHECK(TaskId <> PrerequisiteId),
                FOREIGN KEY(ProjectId, TaskId) REFERENCES tasks(ProjectId, Id) ON DELETE CASCADE,
                FOREIGN KEY(ProjectId, PrerequisiteId) REFERENCES tasks(ProjectId, Id) ON DELETE RESTRICT
            );
            """);
        migrationBuilder.Sql("""
            CREATE TABLE knowledge (
                Id TEXT NOT NULL PRIMARY KEY,
                ProjectId TEXT NOT NULL,
                Title TEXT NOT NULL CHECK(length(trim(Title)) BETWEEN 1 AND 160),
                Content TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL,
                FOREIGN KEY(ProjectId) REFERENCES projects(Id) ON DELETE CASCADE
            );
            """);
        migrationBuilder.Sql("""
            CREATE TABLE decisions (
                Id TEXT NOT NULL PRIMARY KEY,
                ProjectId TEXT NOT NULL,
                Title TEXT NOT NULL,
                Context TEXT NOT NULL,
                Rationale TEXT NOT NULL,
                Alternatives TEXT NOT NULL,
                Consequences TEXT NOT NULL,
                Status INTEGER NOT NULL CHECK(Status BETWEEN 0 AND 3),
                CreatedAtUtc TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL,
                FOREIGN KEY(ProjectId) REFERENCES projects(Id) ON DELETE CASCADE
            );
            """);
        migrationBuilder.Sql("""
            CREATE TABLE evidence (
                Id TEXT NOT NULL PRIMARY KEY,
                ProjectId TEXT NOT NULL,
                TaskId TEXT NULL,
                Kind INTEGER NOT NULL CHECK(Kind BETWEEN 0 AND 4),
                Label TEXT NOT NULL,
                Url TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                FOREIGN KEY(ProjectId) REFERENCES projects(Id) ON DELETE CASCADE,
                FOREIGN KEY(ProjectId, TaskId) REFERENCES tasks(ProjectId, Id) ON DELETE RESTRICT
            );
            """);
        foreach (var sql in new[]
        {
            "CREATE INDEX IX_projects_UpdatedAtUtc ON projects(UpdatedAtUtc)",
            "CREATE INDEX IX_milestones_ProjectId_Status ON milestones(ProjectId, Status)",
            "CREATE INDEX IX_tasks_ProjectId_Status_Priority ON tasks(ProjectId, Status, Priority)",
            "CREATE INDEX IX_tasks_ProjectId_DueAtUtc ON tasks(ProjectId, DueAtUtc)",
            "CREATE INDEX IX_tasks_ProjectId_MilestoneId ON tasks(ProjectId, MilestoneId)",
            "CREATE INDEX IX_task_dependencies_ProjectId_PrerequisiteId ON task_dependencies(ProjectId, PrerequisiteId)",
            "CREATE INDEX IX_knowledge_ProjectId_UpdatedAtUtc ON knowledge(ProjectId, UpdatedAtUtc)",
            "CREATE INDEX IX_decisions_ProjectId_Status ON decisions(ProjectId, Status)",
            "CREATE INDEX IX_evidence_ProjectId_TaskId ON evidence(ProjectId, TaskId)"
        }) migrationBuilder.Sql(sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var table in new[] { "evidence", "task_dependencies", "decisions", "knowledge", "tasks", "milestones", "projects" })
            migrationBuilder.Sql($"DROP TABLE {table}");
    }
}
