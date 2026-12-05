using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Infrastructure.Persistence;

public sealed class SqliteKnowledgeTagStore(IDbContextFactory<ProjectBrainDbContext> factory)
    : IKnowledgeTagStore
{
    public async Task<IReadOnlyList<KnowledgeTag>> ListAsync(
        Guid projectId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        ValidateIds(projectId, entryId);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.KnowledgeTags.AsNoTracking()
            .Where(item => item.ProjectId == projectId && item.KnowledgeId == entryId &&
                db.Knowledge.Any(entry => entry.ProjectId == projectId &&
                    entry.Id == entryId && entry.ArchivedAtUtcTicks == null))
            .OrderBy(item => item.Name)
            .Select(item => new KnowledgeTag(item.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task ReplaceAsync(
        Guid projectId,
        Guid entryId,
        IReadOnlyCollection<KnowledgeTag> tags,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default)
    {
        ValidateIds(projectId, entryId);
        ArgumentNullException.ThrowIfNull(tags);
        if (tags.Count > 20) throw new ArgumentOutOfRangeException(nameof(tags));
        if (tags.Select(item => item.Name).Distinct(StringComparer.Ordinal).Count() != tags.Count)
            throw new ArgumentException("Duplicate tags are not allowed.", nameof(tags));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PersistenceWriteGuard.EnsureWritableProjectAsync(db, projectId, cancellationToken);
        if (!await db.Knowledge.AsNoTracking().AnyAsync(
                item => item.ProjectId == projectId && item.Id == entryId && item.ArchivedAtUtcTicks == null,
                cancellationToken))
            throw new InvalidOperationException("Knowledge entry does not exist in the selected project.");
        await db.KnowledgeTags
            .Where(item => item.ProjectId == projectId && item.KnowledgeId == entryId)
            .ExecuteDeleteAsync(cancellationToken);
        db.KnowledgeTags.AddRange(tags.Select(tag => new KnowledgeTagRow
        {
            ProjectId = projectId,
            KnowledgeId = entryId,
            Name = tag.Name
        }));
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            projectId,
            ActivityKind.Updated,
            ActivityEntityType.Knowledge,
            entryId,
            ActivityOrigin.UserAction,
            "Knowledge tags updated.",
            occurredAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> SearchEntryIdsAsync(
        Guid projectId,
        KnowledgeTag tag,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tag);
        PersistenceWriteGuard.ValidatePage(projectId, limit, offset);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.KnowledgeTags.AsNoTracking()
            .Where(item => item.ProjectId == projectId && item.Name == tag.Name &&
                db.Knowledge.Any(entry => entry.ProjectId == projectId &&
                    entry.Id == item.KnowledgeId && entry.ArchivedAtUtcTicks == null))
            .OrderBy(item => item.KnowledgeId)
            .Skip(offset)
            .Take(limit)
            .Select(item => item.KnowledgeId)
            .ToListAsync(cancellationToken);
    }

    private static void ValidateIds(Guid projectId, Guid entryId)
    {
        if (projectId == Guid.Empty || entryId == Guid.Empty)
            throw new ArgumentException("Project and knowledge entry IDs are required.");
    }
}
