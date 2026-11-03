using Microsoft.EntityFrameworkCore;
using ProjectBrain.Domain.Planning;
using TaskStatus = ProjectBrain.Domain.Planning.TaskStatus;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Project-scoped task reconstruction and compare-and-swap updates.</summary>
public sealed class TaskAggregateStore(IDbContextFactory<ProjectBrainDbContext> factory)
{
    public async Task<ProjectTask?> LoadAsync(Guid projectId, Guid taskId, CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || taskId == Guid.Empty)
            throw new ArgumentException("Project and task IDs are required.");
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Tasks.AsNoTracking().SingleOrDefaultAsync(
            t => t.ProjectId == projectId && t.Id == taskId, cancellationToken);
        return row is null ? null : ProjectTask.Rehydrate(
            row.Id, row.ProjectId, row.MilestoneId, row.Title, row.Description,
            (TaskStatus)row.Status, (TaskPriority)row.Priority, row.BlockReason,
            row.DueAtUtc, row.CreatedAtUtc, row.UpdatedAtUtc);
    }

    public async Task SaveAsync(
        ProjectTask task, DateTimeOffset expectedUpdatedAtUtc, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (expectedUpdatedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Expected timestamp must be UTC.", nameof(expectedUpdatedAtUtc));
        if (task.UpdatedAtUtc <= expectedUpdatedAtUtc)
            throw new InvalidOperationException("A task update must advance its timestamp.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var project = await db.Projects.AsNoTracking().SingleOrDefaultAsync(
            p => p.Id == task.ProjectId, cancellationToken);
        if (project is null || project.Lifecycle == (int)ProjectLifecycle.Archived)
            throw new InvalidOperationException("Task updates require an existing, non-archived project.");

        // ExecuteUpdate emits one conditional UPDATE and reports affected rows.
        // This prevents stale writers from overwriting a newer task version.
        var affected = await db.Tasks
            .Where(t => t.Id == task.Id && t.ProjectId == task.ProjectId &&
                t.UpdatedAtUtc == expectedUpdatedAtUtc)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.Title, task.Title)
                .SetProperty(t => t.Description, task.Description)
                .SetProperty(t => t.Status, (int)task.Status)
                .SetProperty(t => t.Priority, (int)task.Priority)
                .SetProperty(t => t.BlockReason, task.BlockReason)
                .SetProperty(t => t.MilestoneId, task.MilestoneId)
                .SetProperty(t => t.DueAtUtc, task.DueAtUtc)
                .SetProperty(t => t.UpdatedAtUtc, task.UpdatedAtUtc), cancellationToken);
        if (affected != 1)
            throw new InvalidOperationException("Task was modified or removed. Reload before retrying.");
        await transaction.CommitAsync(cancellationToken);
    }
}
