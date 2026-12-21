using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Common;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Validated, project-scoped knowledge persistence.</summary>
public sealed partial class SqliteKnowledgeEntryStore(IDbContextFactory<ProjectBrainDbContext> factory) : IKnowledgeEntryStore
{
    public async Task AddAsync(KnowledgeEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PersistenceWriteGuard.EnsureWritableProjectAsync(db, entry.ProjectId, cancellationToken);
        db.Knowledge.Add(new KnowledgeRow
        {
            Id = entry.Id,
            ProjectId = entry.ProjectId,
            Title = entry.Title,
            Content = entry.Content,
            CreatedAtUtc = entry.CreatedAtUtc,
            UpdatedAtUtc = entry.UpdatedAtUtc
        });
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            entry.ProjectId,
            ActivityKind.Created,
            ActivityEntityType.Knowledge,
            entry.Id,
            ActivityOrigin.UserAction,
            "Knowledge entry created.",
            entry.CreatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<VersionedAggregate<KnowledgeEntry>?> LoadAsync(
        Guid projectId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || entryId == Guid.Empty)
            throw new ArgumentException("Project and knowledge entry IDs are required.");
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Knowledge.AsNoTracking().SingleOrDefaultAsync(
            entry => entry.ProjectId == projectId && entry.Id == entryId &&
                entry.ArchivedAtUtcTicks == null,
            cancellationToken);
        return row is null ? null : Rehydrate(row);
    }

    public async Task<IReadOnlyList<VersionedAggregate<KnowledgeEntry>>> ListAsync(
        Guid projectId,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        PersistenceWriteGuard.ValidatePage(projectId, limit, offset);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Knowledge.AsNoTracking()
            .Where(entry => entry.ProjectId == projectId)
            .Where(entry => entry.ArchivedAtUtcTicks == null)
            .OrderBy(entry => entry.Title)
            .ThenBy(entry => entry.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return rows.Select(Rehydrate).ToArray();
    }

    public async Task<IReadOnlyList<VersionedAggregate<KnowledgeEntry>>> SearchAsync(
        Guid projectId,
        string? query,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        PersistenceWriteGuard.ValidatePage(projectId, limit, offset);
        var term = (query ?? string.Empty).Trim();
        if (term.Length > 120)
            throw new ArgumentException("Search text cannot exceed 120 characters.", nameof(query));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var entries = db.Knowledge.AsNoTracking().Where(
            entry => entry.ProjectId == projectId && entry.ArchivedAtUtcTicks == null);
        if (term.Length > 0)
            entries = entries.Where(entry =>
                EF.Functions.Like(entry.Title, $"%{term}%") ||
                EF.Functions.Like(entry.Content, $"%{term}%"));
        var rows = await entries
            .OrderBy(entry => entry.Title)
            .ThenBy(entry => entry.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return rows.Select(Rehydrate).ToArray();
    }

    public async Task<IReadOnlyList<VersionedAggregate<KnowledgeEntry>>> RecentAsync(
        Guid projectId, int limit, CancellationToken cancellationToken = default)
    {
        PersistenceWriteGuard.ValidatePage(projectId, limit, 0);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        // SQLite stores these validated UTC timestamps as sortable text.
        var rows = await db.Knowledge.FromSqlInterpolated($"""
            SELECT * FROM knowledge WHERE ProjectId = {projectId} AND ArchivedAtUtcTicks IS NULL
            ORDER BY UpdatedAtUtc DESC, Id LIMIT {limit}
            """).AsNoTracking().ToListAsync(cancellationToken);
        return rows.Select(Rehydrate).ToArray();
    }

    public async Task<long> SaveAsync(
        KnowledgeEntry entry,
        long expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var nextRevision = PersistenceWriteGuard.NextRevision(expectedRevision);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var affected = await db.Knowledge
            .Where(row => row.Id == entry.Id && row.ProjectId == entry.ProjectId &&
                row.ArchivedAtUtcTicks == null &&
                row.Revision == expectedRevision &&
                db.Projects.Any(project => project.Id == entry.ProjectId &&
                    project.Lifecycle != (int)ProjectLifecycle.Archived))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Title, entry.Title)
                .SetProperty(row => row.Content, entry.Content)
                .SetProperty(row => row.UpdatedAtUtc, entry.UpdatedAtUtc)
                .SetProperty(row => row.Revision, nextRevision), cancellationToken);
        if (affected != 1)
        {
            await PersistenceWriteGuard.EnsureWritableProjectAsync(db, entry.ProjectId, cancellationToken);
            throw new KnowledgeEntryConcurrencyException("Knowledge entry was modified or removed. Reload before retrying.");
        }
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            entry.ProjectId,
            ActivityKind.Updated,
            ActivityEntityType.Knowledge,
            entry.Id,
            ActivityOrigin.UserAction,
            "Knowledge entry updated.",
            entry.UpdatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return nextRevision;
    }

    private static VersionedAggregate<KnowledgeEntry> Rehydrate(KnowledgeRow row) => new(
        KnowledgeEntry.Rehydrate(
            row.Id,
            row.ProjectId,
            row.Title,
            row.Content,
            row.CreatedAtUtc,
            row.UpdatedAtUtc),
        row.Revision);
}
