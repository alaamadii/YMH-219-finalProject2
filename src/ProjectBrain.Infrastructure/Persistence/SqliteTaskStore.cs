using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Project-scoped task inserts and atomic cycle-safe dependency writes.</summary>
public sealed class SqliteTaskStore(IDbContextFactory<ProjectBrainDbContext> factory) : ITaskStore
{
    internal static TaskPlan ReadPlan(string? json) => json == null ? new() :
        System.Text.Json.JsonSerializer.Deserialize<TaskPlan>(json) ?? throw new InvalidDataException("Invalid task plan.");

    public async Task AddAsync(ProjectTask task, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var project = await db.Projects.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == task.ProjectId, cancellationToken);
        if (project is null) throw new InvalidOperationException("Project does not exist.");
        if (project.Lifecycle == (int)ProjectLifecycle.Archived)
            throw new InvalidOperationException("Archived projects cannot accept new tasks.");
        db.Tasks.Add(new TaskRow
        {
            Id = task.Id,
            ProjectId = task.ProjectId,
            MilestoneId = task.MilestoneId,
            Title = task.Title,
            Description = task.Description,
            Status = (int)task.Status,
            Priority = (int)task.Priority,
            BlockReason = task.BlockReason,
            PlanJson = System.Text.Json.JsonSerializer.Serialize(task.Plan),
            DueAtUtc = task.DueAtUtc,
            CreatedAtUtc = task.CreatedAtUtc,
            UpdatedAtUtc = task.UpdatedAtUtc
        });
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            task.ProjectId,
            ActivityKind.Created,
            ActivityEntityType.Task,
            task.Id,
            ActivityOrigin.UserAction,
            $"Task created ({task.Priority}, {task.Plan.Column(task.Status)}).",
            task.CreatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TaskSnapshot>> ListAsync(
        Guid projectId, int limit = 100, int offset = 0, CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        if (limit is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(limit));
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Tasks.AsNoTracking().Where(t => t.ProjectId == projectId && t.ArchivedAtUtcTicks == null)
            .OrderBy(t => t.Id)
            .Skip(offset).Take(limit)
            .Select(t => new TaskSnapshot(t.Id, t.ProjectId, t.MilestoneId, t.Title, t.Description,
                (PlanningTaskStatus)t.Status, (TaskPriority)t.Priority, t.BlockReason, t.DueAtUtc,
                t.CreatedAtUtc, t.UpdatedAtUtc, t.Revision)
            { Plan = ReadPlan(t.PlanJson) })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TaskDependency>> ListDependenciesAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.TaskDependencies.AsNoTracking()
            .Where(dependency => dependency.ProjectId == projectId)
            .OrderBy(dependency => dependency.TaskId)
            .ThenBy(dependency => dependency.PrerequisiteId)
            .Select(dependency => new TaskDependency(dependency.TaskId, dependency.PrerequisiteId))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// SQLite serializes writers; a single recursive-CTE INSERT rejects cross-project edges
    /// and cycles without a read-then-write race. Returns false if the edge already exists.
    /// </summary>
    public async Task<bool> AddDependencyAsync(
        Guid projectId, Guid taskId, Guid prerequisiteId, CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || taskId == Guid.Empty || prerequisiteId == Guid.Empty)
            throw new ArgumentException("Project and task IDs must be nonempty.");
        if (taskId == prerequisiteId)
            throw new InvalidOperationException("A task cannot depend on itself.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // SQLite recursive CTE uses UNION (not UNION ALL), deduplicating nodes even if
        // pre-existing corrupted data already contains a cycle.
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH RECURSIVE reachable(id) AS (
                SELECT PrerequisiteId FROM task_dependencies
                  WHERE ProjectId = {projectId} AND TaskId = {prerequisiteId}
                UNION
                SELECT d.PrerequisiteId FROM task_dependencies d
                  JOIN reachable r ON d.TaskId = r.id
                  WHERE d.ProjectId = {projectId}
            )
            INSERT INTO task_dependencies (ProjectId, TaskId, PrerequisiteId)
            SELECT {projectId}, {taskId}, {prerequisiteId}
            WHERE EXISTS (SELECT 1 FROM projects WHERE Id = {projectId} AND Lifecycle <> {(int)ProjectLifecycle.Archived})
              AND EXISTS (SELECT 1 FROM tasks WHERE ProjectId = {projectId} AND Id = {taskId} AND ArchivedAtUtcTicks IS NULL)
              AND EXISTS (SELECT 1 FROM tasks WHERE ProjectId = {projectId} AND Id = {prerequisiteId} AND ArchivedAtUtcTicks IS NULL)
              AND NOT EXISTS (SELECT 1 FROM reachable WHERE id = {taskId})
              AND NOT EXISTS (
                  SELECT 1 FROM task_dependencies
                  WHERE ProjectId = {projectId} AND TaskId = {taskId} AND PrerequisiteId = {prerequisiteId}
              );
            """, cancellationToken);

        if (inserted == 1)
        {
            db.ActivityEvents.Add(SqliteActivityEventStore.Row(
                projectId,
                ActivityKind.DependencyAdded,
                ActivityEntityType.TaskDependency,
                taskId,
                ActivityOrigin.UserAction,
                "Task dependency added.",
                DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        if (inserted != 0) throw new InvalidOperationException("Unexpected dependency write count.");

        // Differentiate idempotency from rejected writes without exposing implementation details.
        var alreadyExists = await db.TaskDependencies.AsNoTracking().AnyAsync(
            d => d.ProjectId == projectId && d.TaskId == taskId && d.PrerequisiteId == prerequisiteId,
            cancellationToken);
        if (alreadyExists) return false;
        throw new InvalidOperationException("Dependency rejected: project archived, task missing, cross-project link or cycle.");
    }

    public async Task<bool> RemoveDependencyAsync(
        Guid projectId, Guid taskId, Guid prerequisiteId, CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || taskId == Guid.Empty || prerequisiteId == Guid.Empty)
            throw new ArgumentException("Project and task IDs must be nonempty.");
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var deleted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM task_dependencies
            WHERE ProjectId = {projectId} AND TaskId = {taskId} AND PrerequisiteId = {prerequisiteId}
              AND EXISTS (SELECT 1 FROM projects WHERE Id = {projectId} AND Lifecycle <> {(int)ProjectLifecycle.Archived});
            """, cancellationToken);
        if (deleted == 0) return false;
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            projectId,
            ActivityKind.DependencyRemoved,
            ActivityEntityType.TaskDependency,
            taskId,
            ActivityOrigin.UserAction,
            "Task dependency removed.",
            DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
