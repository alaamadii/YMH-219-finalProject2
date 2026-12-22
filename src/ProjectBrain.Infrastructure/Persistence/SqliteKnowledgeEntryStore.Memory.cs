using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Infrastructure.Persistence;

public sealed partial class SqliteKnowledgeEntryStore
{
    private static MemoryMetadata Metadata(string? json, MemoryCategory fallback = MemoryCategory.Knowledge) =>
        json == null ? new(fallback) : JsonSerializer.Deserialize<MemoryMetadata>(json)
            ?? throw new InvalidDataException("Invalid memory metadata.");

    private static string Labels(KnowledgeRow row) =>
        string.Join(", ", row.Tags.Select(t => t.Name).Order(StringComparer.Ordinal));

    public async Task<IReadOnlyList<ProjectMemory>> ReadMemoriesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var entries = await db.Knowledge.AsNoTracking().Include(k => k.Tags)
            .Where(k => k.ProjectId == projectId && k.ArchivedAtUtcTicks == null).ToListAsync(cancellationToken);
        var decisions = await db.Decisions.AsNoTracking()
            .Where(d => d.ProjectId == projectId && d.ArchivedAtUtcTicks == null).ToListAsync(cancellationToken);
        var metadata = entries.ToDictionary(k => k.Id, k => Metadata(k.MemoryJson,
            k.Title.StartsWith("Conversation / ", StringComparison.Ordinal)
                ? MemoryCategory.DevelopmentSession : MemoryCategory.Knowledge));
        var result = new List<ProjectMemory>();
        foreach (var k in entries)
        {
            var meta = metadata[k.Id] with { Tags = Labels(k) };
            if (meta.SolutionId is Guid solution && metadata.GetValueOrDefault(solution)?.Category != MemoryCategory.Solution)
                meta = meta with { Resolved = false };
            result.Add(new(projectId, k.Id, k.Revision, k.CreatedAtUtc, k.UpdatedAtUtc, new(k.Title, k.Content, meta)));
        }
        foreach (var d in decisions)
            result.Add(new(projectId, d.Id, d.Revision, d.CreatedAtUtc, d.UpdatedAtUtc,
                new(d.Title, d.Context, Metadata(d.MemoryJson, MemoryCategory.Decision),
                    d.Rationale, d.Consequences, d.Alternatives), (DecisionStatus)d.Status));
        return result;
    }

    public async Task<Guid> WriteMemoryAsync(Guid projectId, MemoryDraft draft, ProjectMemory? original,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await PersistenceWriteGuard.EnsureWritableProjectAsync(db, projectId, cancellationToken);
        var meta = draft.Metadata;
        if (meta.TaskId is Guid task && !await db.Tasks.AnyAsync(t => t.Id == task &&
                t.ProjectId == projectId && t.ArchivedAtUtcTicks == null, cancellationToken))
            throw new InvalidOperationException("Choose an active task from this project.");
        if (meta.MilestoneId is Guid milestone && !await db.Milestones.AnyAsync(m => m.Id == milestone &&
                m.ProjectId == projectId && m.ArchivedAtUtcTicks == null, cancellationToken))
            throw new InvalidOperationException("Choose an active milestone from this project.");
        if (meta.SolutionId is Guid solution)
        {
            var target = await db.Knowledge.SingleOrDefaultAsync(k => k.ProjectId == projectId &&
                k.Id == solution && k.ArchivedAtUtcTicks == null, cancellationToken);
            if (target == null || target.Id == original?.Id || Metadata(target.MemoryJson).Category != MemoryCategory.Solution)
                throw new InvalidOperationException("Choose an active solution from this project.");
        }
        var decision = meta.Category == MemoryCategory.Decision;
        Guid id;
        if (decision)
        {
            DecisionRow row;
            TechnicalDecision entry;
            if (original == null)
            {
                entry = TechnicalDecision.Create(projectId, draft.Title, draft.Content, draft.Rationale,
                    draft.Alternatives, draft.Consequences, now);
                row = new() { ProjectId = projectId, Id = entry.Id, CreatedAtUtc = now, Status = (int)entry.Status };
                db.Decisions.Add(row);
            }
            else
            {
                row = await db.Decisions.SingleOrDefaultAsync(d => d.ProjectId == projectId && d.Id == original.Id &&
                    d.ArchivedAtUtcTicks == null && d.Revision == original.Revision, cancellationToken) ?? throw Stale();
                entry = TechnicalDecision.Rehydrate(row.Id, projectId, row.Title, row.Context, row.Rationale,
                    row.Alternatives, row.Consequences, (DecisionStatus)row.Status, row.CreatedAtUtc, row.UpdatedAtUtc);
                entry.UpdateDetails(draft.Title, draft.Content, draft.Rationale, draft.Alternatives, draft.Consequences, now);
                row.Revision = checked(row.Revision + 1);
            }
            id = row.Id;
            row.Title = entry.Title;
            row.Context = entry.Context;
            row.Rationale = entry.Rationale;
            row.Consequences = entry.Consequences;
            row.Alternatives = entry.Alternatives;
            row.UpdatedAtUtc = now;
            row.MemoryJson = JsonSerializer.Serialize(meta);
        }
        else
        {
            KnowledgeRow row;
            KnowledgeEntry entry;
            if (original == null)
            {
                entry = KnowledgeEntry.Create(projectId, draft.Title, draft.Content, now);
                row = new() { ProjectId = projectId, Id = entry.Id, CreatedAtUtc = now };
                db.Knowledge.Add(row);
            }
            else
            {
                row = await db.Knowledge.Include(k => k.Tags).SingleOrDefaultAsync(k => k.ProjectId == projectId &&
                    k.Id == original.Id && k.ArchivedAtUtcTicks == null && k.Revision == original.Revision,
                    cancellationToken) ?? throw Stale();
                if (Labels(row) != original.Value.Metadata.Tags) throw Stale();
                if (Metadata(row.MemoryJson).Category == MemoryCategory.Solution && meta.Category != MemoryCategory.Solution)
                {
                    var links = await db.Knowledge.Where(k => k.ProjectId == projectId && k.MemoryJson != null)
                        .Select(k => k.MemoryJson).ToListAsync(cancellationToken);
                    if (links.Any(json => Metadata(json).SolutionId == row.Id))
                        throw new InvalidOperationException("Unlink this solution from its problems before changing category.");
                }
                entry = KnowledgeEntry.Rehydrate(row.Id, projectId, row.Title, row.Content, row.CreatedAtUtc, row.UpdatedAtUtc);
                entry.Update(draft.Title, draft.Content, now);
                row.Revision = checked(row.Revision + 1);
            }
            id = row.Id;
            row.Title = entry.Title;
            row.Content = entry.Content;
            row.UpdatedAtUtc = now;
            row.MemoryJson = JsonSerializer.Serialize(meta with { Tags = "" });
            var tags = meta.TagNames();
            db.KnowledgeTags.RemoveRange(row.Tags.Where(t => !tags.Contains(t.Name, StringComparer.Ordinal)).ToArray());
            foreach (var name in tags.Except(row.Tags.Select(t => t.Name), StringComparer.Ordinal).ToArray())
                row.Tags.Add(new KnowledgeTagRow { KnowledgeId = id, ProjectId = projectId, Name = name });
        }

        db.ActivityEvents.Add(SqliteActivityEventStore.Row(projectId, original == null ? ActivityKind.Created : ActivityKind.Updated,
            decision ? ActivityEntityType.Decision : ActivityEntityType.Knowledge, id, ActivityOrigin.UserAction,
            $"{meta.Category} {(original == null ? "created" : "updated")} ({meta.Importance})" +
            (meta.Category == MemoryCategory.Problem ? meta.Resolved ? " · resolved" : " · unresolved" : ""), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    private static KnowledgeEntryConcurrencyException Stale() =>
        new("Memory changed or was archived. Reload before saving.");
}
