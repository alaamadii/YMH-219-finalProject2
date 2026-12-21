using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Common;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Planning;
using TaskStatus = ProjectBrain.Domain.Planning.TaskStatus;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Project-scoped task reconstruction and compare-and-swap updates.</summary>
public sealed class TaskAggregateStore(IDbContextFactory<ProjectBrainDbContext> factory) : ITaskAggregateStore
{
    public async Task<VersionedAggregate<ProjectTask>?> LoadAsync(
        Guid projectId,
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || taskId == Guid.Empty)
            throw new ArgumentException("Project and task IDs are required.");
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Tasks.AsNoTracking().SingleOrDefaultAsync(
            t => t.ProjectId == projectId && t.Id == taskId && t.ArchivedAtUtcTicks == null,
            cancellationToken);
        return row is null
            ? null
            : new VersionedAggregate<ProjectTask>(
                ProjectTask.Rehydrate(
                    row.Id,
                    row.ProjectId,
                    row.MilestoneId,
                    row.Title,
                    row.Description,
                    (TaskStatus)row.Status,
                    (TaskPriority)row.Priority,
                    row.BlockReason,
                    row.DueAtUtc,
                    row.CreatedAtUtc,
                    row.UpdatedAtUtc, SqliteTaskStore.ReadPlan(row.PlanJson)),
                row.Revision);
    }

    public async Task<long> SaveAsync(
        ProjectTask task,
        long expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (expectedRevision <= 0 || expectedRevision == long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(expectedRevision));
        var nextRevision = expectedRevision + 1;

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var plan = System.Text.Json.JsonSerializer.Serialize(task.Plan);
        var affected = await db.Tasks
            .Where(t => t.Id == task.Id && t.ProjectId == task.ProjectId &&
                t.ArchivedAtUtcTicks == null &&
                t.Revision == expectedRevision &&
                db.Projects.Any(p => p.Id == task.ProjectId &&
                    p.Lifecycle != (int)ProjectLifecycle.Archived))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.PlanJson, plan)
                .SetProperty(t => t.Title, task.Title)
                .SetProperty(t => t.Description, task.Description)
                .SetProperty(t => t.Status, (int)task.Status)
                .SetProperty(t => t.Priority, (int)task.Priority)
                .SetProperty(t => t.BlockReason, task.BlockReason)
                .SetProperty(t => t.MilestoneId, task.MilestoneId)
                .SetProperty(t => t.DueAtUtc, task.DueAtUtc)
                .SetProperty(t => t.UpdatedAtUtc, task.UpdatedAtUtc)
                .SetProperty(t => t.Revision, nextRevision), cancellationToken);
        if (affected != 1)
        {
            var lifecycle = await db.Projects.AsNoTracking()
                .Where(p => p.Id == task.ProjectId)
                .Select(p => (int?)p.Lifecycle)
                .SingleOrDefaultAsync(cancellationToken);
            if (lifecycle is null || lifecycle == (int)ProjectLifecycle.Archived)
                throw new InvalidOperationException("Task updates require an existing, non-archived project.");
            throw new TaskConcurrencyException("Task was modified or removed. Reload before retrying.");
        }
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            task.ProjectId,
            ActivityKind.Updated,
            ActivityEntityType.Task,
            task.Id,
            ActivityOrigin.UserAction,
            $"Task updated: {task.Plan.Column(task.Status)} ({task.Status}), {task.Priority}, {task.Plan.Subtasks().Count(s => s.Done)}/{task.Plan.Subtasks().Count()} subtasks done.",
            task.UpdatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return nextRevision;
    }
}
