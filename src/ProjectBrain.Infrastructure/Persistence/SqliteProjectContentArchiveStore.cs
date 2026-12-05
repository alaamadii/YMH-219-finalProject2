using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Activity;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Non-destructive child-record archival with relationship-preserving guards.</summary>
public sealed class SqliteProjectContentArchiveStore(IDbContextFactory<ProjectBrainDbContext> factory)
    : IProjectContentArchiveStore
{
    public async Task<bool> SetArchivedAsync(
        Guid projectId,
        ProjectContentType type,
        Guid contentId,
        bool archived,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default)
    {
        Validate(projectId, type, contentId);
        var ticks = occurredAtUtc.ToUniversalTime().UtcTicks;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PersistenceWriteGuard.EnsureWritableProjectAsync(db, projectId, cancellationToken);

        var result = type switch
        {
            ProjectContentType.Milestone => await SetMilestoneAsync(db, projectId, contentId, archived, ticks, cancellationToken),
            ProjectContentType.Task => await SetTaskAsync(db, projectId, contentId, archived, ticks, cancellationToken),
            ProjectContentType.Knowledge => await SetKnowledgeAsync(db, projectId, contentId, archived, ticks, cancellationToken),
            ProjectContentType.Decision => await SetDecisionAsync(db, projectId, contentId, archived, ticks, cancellationToken),
            ProjectContentType.Evidence => await SetEvidenceAsync(db, projectId, contentId, archived, ticks, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        if (!result.Changed) return false;

        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            projectId,
            ActivityKind.Updated,
            result.EntityType,
            contentId,
            ActivityOrigin.UserAction,
            $"{result.Label} {(archived ? "archived" : "restored")}.",
            occurredAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<ArchivedProjectContent>> ListArchivedAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (!await db.Projects.AsNoTracking().AnyAsync(item => item.Id == projectId, cancellationToken))
            throw new ProjectNotFoundException(projectId);

        var result = new List<ArchivedProjectContent>();
        var milestones = await db.Milestones.AsNoTracking()
            .Where(item => item.ProjectId == projectId && item.ArchivedAtUtcTicks != null)
            .Select(item => new { item.Id, item.Title, ArchivedAt = item.ArchivedAtUtcTicks!.Value })
            .ToListAsync(cancellationToken);
        result.AddRange(milestones.Select(item =>
            Archived(ProjectContentType.Milestone, item.Id, item.Title, item.ArchivedAt)));
        var tasks = await db.Tasks.AsNoTracking()
            .Where(item => item.ProjectId == projectId && item.ArchivedAtUtcTicks != null)
            .Select(item => new { item.Id, item.Title, ArchivedAt = item.ArchivedAtUtcTicks!.Value })
            .ToListAsync(cancellationToken);
        result.AddRange(tasks.Select(item =>
            Archived(ProjectContentType.Task, item.Id, item.Title, item.ArchivedAt)));
        var knowledge = await db.Knowledge.AsNoTracking()
            .Where(item => item.ProjectId == projectId && item.ArchivedAtUtcTicks != null)
            .Select(item => new { item.Id, item.Title, ArchivedAt = item.ArchivedAtUtcTicks!.Value })
            .ToListAsync(cancellationToken);
        result.AddRange(knowledge.Select(item =>
            Archived(ProjectContentType.Knowledge, item.Id, item.Title, item.ArchivedAt)));
        var decisions = await db.Decisions.AsNoTracking()
            .Where(item => item.ProjectId == projectId && item.ArchivedAtUtcTicks != null)
            .Select(item => new { item.Id, item.Title, ArchivedAt = item.ArchivedAtUtcTicks!.Value })
            .ToListAsync(cancellationToken);
        result.AddRange(decisions.Select(item =>
            Archived(ProjectContentType.Decision, item.Id, item.Title, item.ArchivedAt)));
        var evidence = await db.Evidence.AsNoTracking()
            .Where(item => item.ProjectId == projectId && item.ArchivedAtUtcTicks != null)
            .Select(item => new { item.Id, item.Label, ArchivedAt = item.ArchivedAtUtcTicks!.Value })
            .ToListAsync(cancellationToken);
        result.AddRange(evidence.Select(item =>
            Archived(ProjectContentType.Evidence, item.Id, item.Label, item.ArchivedAt)));
        return result.OrderByDescending(item => item.ArchivedAtUtc).ThenBy(item => item.Type).ThenBy(item => item.Id).ToArray();
    }

    private static async Task<ArchiveResult> SetMilestoneAsync(
        ProjectBrainDbContext db, Guid projectId, Guid id, bool archived, long ticks, CancellationToken token)
    {
        var state = await db.Milestones.AsNoTracking().Where(item => item.ProjectId == projectId && item.Id == id)
            .Select(item => new { item.ArchivedAtUtcTicks }).SingleOrDefaultAsync(token)
            ?? throw Missing(ProjectContentType.Milestone, id);
        if ((state.ArchivedAtUtcTicks is not null) == archived) return ArchiveResult.Unchanged;
        if (archived && await db.Tasks.AsNoTracking().AnyAsync(
                item => item.ProjectId == projectId && item.MilestoneId == id && item.ArchivedAtUtcTicks == null,
                token))
            throw new InvalidOperationException("A milestone with assigned tasks cannot be archived.");
        await db.Milestones.Where(item => item.ProjectId == projectId && item.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ArchivedAtUtcTicks, archived ? ticks : null)
                .SetProperty(item => item.Revision, item => item.Revision + 1), token);
        return new(true, ActivityEntityType.Milestone, "Milestone");
    }

    private static async Task<ArchiveResult> SetTaskAsync(
        ProjectBrainDbContext db, Guid projectId, Guid id, bool archived, long ticks, CancellationToken token)
    {
        var state = await db.Tasks.AsNoTracking().Where(item => item.ProjectId == projectId && item.Id == id)
            .Select(item => new { item.ArchivedAtUtcTicks }).SingleOrDefaultAsync(token)
            ?? throw Missing(ProjectContentType.Task, id);
        if ((state.ArchivedAtUtcTicks is not null) == archived) return ArchiveResult.Unchanged;
        if (archived && (await db.TaskDependencies.AsNoTracking().AnyAsync(
                item => item.ProjectId == projectId && (item.TaskId == id || item.PrerequisiteId == id), token) ||
            await db.Evidence.AsNoTracking().AnyAsync(
                item => item.ProjectId == projectId && item.TaskId == id && item.ArchivedAtUtcTicks == null,
                token)))
            throw new InvalidOperationException("Remove task dependencies and evidence links before archiving the task.");
        await db.Tasks.Where(item => item.ProjectId == projectId && item.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ArchivedAtUtcTicks, archived ? ticks : null)
                .SetProperty(item => item.Revision, item => item.Revision + 1), token);
        return new(true, ActivityEntityType.Task, "Task");
    }

    private static async Task<ArchiveResult> SetKnowledgeAsync(
        ProjectBrainDbContext db, Guid projectId, Guid id, bool archived, long ticks, CancellationToken token)
    {
        var state = await db.Knowledge.AsNoTracking().Where(item => item.ProjectId == projectId && item.Id == id)
            .Select(item => new { item.ArchivedAtUtcTicks }).SingleOrDefaultAsync(token)
            ?? throw Missing(ProjectContentType.Knowledge, id);
        if ((state.ArchivedAtUtcTicks is not null) == archived) return ArchiveResult.Unchanged;
        await db.Knowledge.Where(item => item.ProjectId == projectId && item.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ArchivedAtUtcTicks, archived ? ticks : null)
                .SetProperty(item => item.Revision, item => item.Revision + 1), token);
        return new(true, ActivityEntityType.Knowledge, "Knowledge entry");
    }

    private static async Task<ArchiveResult> SetDecisionAsync(
        ProjectBrainDbContext db, Guid projectId, Guid id, bool archived, long ticks, CancellationToken token)
    {
        var state = await db.Decisions.AsNoTracking().Where(item => item.ProjectId == projectId && item.Id == id)
            .Select(item => new { item.ArchivedAtUtcTicks }).SingleOrDefaultAsync(token)
            ?? throw Missing(ProjectContentType.Decision, id);
        if ((state.ArchivedAtUtcTicks is not null) == archived) return ArchiveResult.Unchanged;
        await db.Decisions.Where(item => item.ProjectId == projectId && item.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ArchivedAtUtcTicks, archived ? ticks : null)
                .SetProperty(item => item.Revision, item => item.Revision + 1), token);
        return new(true, ActivityEntityType.Decision, "Technical decision");
    }

    private static async Task<ArchiveResult> SetEvidenceAsync(
        ProjectBrainDbContext db, Guid projectId, Guid id, bool archived, long ticks, CancellationToken token)
    {
        var state = await db.Evidence.AsNoTracking().Where(item => item.ProjectId == projectId && item.Id == id)
            .Select(item => new { item.ArchivedAtUtcTicks }).SingleOrDefaultAsync(token)
            ?? throw Missing(ProjectContentType.Evidence, id);
        if ((state.ArchivedAtUtcTicks is not null) == archived) return ArchiveResult.Unchanged;
        await db.Evidence.Where(item => item.ProjectId == projectId && item.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(
                item => item.ArchivedAtUtcTicks, archived ? ticks : null), token);
        return new(true, ActivityEntityType.Evidence, "Evidence reference");
    }

    private static ArchivedProjectContent Archived(ProjectContentType type, Guid id, string label, long ticks) =>
        new(type, id, label, new DateTimeOffset(ticks, TimeSpan.Zero));

    private static InvalidOperationException Missing(ProjectContentType type, Guid id) =>
        new($"{type} '{id}' was not found in the selected project.");

    private static void Validate(Guid projectId, ProjectContentType type, Guid contentId)
    {
        if (projectId == Guid.Empty || contentId == Guid.Empty)
            throw new ArgumentException("Project and content IDs are required.");
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
    }

    private sealed record ArchiveResult(bool Changed, ActivityEntityType EntityType, string Label)
    {
        public static ArchiveResult Unchanged { get; } = new(false, default, "");
    }
}
