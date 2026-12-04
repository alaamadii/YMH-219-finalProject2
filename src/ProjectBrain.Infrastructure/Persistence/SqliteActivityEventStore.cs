using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Activity;
using ProjectBrain.Domain.Activity;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Read-only project timeline; events are written only inside successful mutation transactions.</summary>
public sealed class SqliteActivityEventStore(IDbContextFactory<ProjectBrainDbContext> factory)
    : IActivityEventStore
{
    public async Task<IReadOnlyList<ActivityEvent>> ListAsync(
        Guid projectId,
        ActivityEventFilter? filter = null,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        if (limit is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(limit));
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        filter ??= new ActivityEventFilter();
        Validate(filter);

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var events = db.ActivityEvents.AsNoTracking().Where(item => item.ProjectId == projectId);
        if (filter.Kind.HasValue) events = events.Where(item => item.Kind == (int)filter.Kind.Value);
        if (filter.EntityType.HasValue)
            events = events.Where(item => item.EntityType == (int)filter.EntityType.Value);
        if (filter.Origin.HasValue) events = events.Where(item => item.Origin == (int)filter.Origin.Value);
        if (filter.FromUtc.HasValue)
        {
            var fromTicks = filter.FromUtc.Value.ToUniversalTime().UtcTicks;
            events = events.Where(item => item.OccurredAtUtcTicks >= fromTicks);
        }
        if (filter.ToUtc.HasValue)
        {
            var toTicks = filter.ToUtc.Value.ToUniversalTime().UtcTicks;
            events = events.Where(item => item.OccurredAtUtcTicks <= toTicks);
        }
        var search = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
            events = events.Where(item => EF.Functions.Like(item.Summary, $"%{search}%"));

        var rows = await events
            .OrderByDescending(item => item.OccurredAtUtcTicks)
            .ThenByDescending(item => item.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return rows.Select(Rehydrate).ToArray();
    }

    internal static ActivityEventRow Row(
        Guid projectId,
        ActivityKind kind,
        ActivityEntityType entityType,
        Guid? relatedEntityId,
        ActivityOrigin origin,
        string summary,
        DateTimeOffset occurredAtUtc)
    {
        var item = ActivityEvent.Create(
            projectId, kind, entityType, relatedEntityId, origin, summary, occurredAtUtc);
        return new ActivityEventRow
        {
            Id = item.Id,
            ProjectId = item.ProjectId,
            Kind = (int)item.Kind,
            EntityType = (int)item.EntityType,
            RelatedEntityId = item.RelatedEntityId,
            Origin = (int)item.Origin,
            Summary = item.Summary,
            OccurredAtUtcTicks = item.OccurredAtUtc.UtcTicks
        };
    }

    private static ActivityEvent Rehydrate(ActivityEventRow row) => ActivityEvent.Rehydrate(
        row.Id,
        row.ProjectId,
        (ActivityKind)row.Kind,
        (ActivityEntityType)row.EntityType,
        row.RelatedEntityId,
        (ActivityOrigin)row.Origin,
        row.Summary,
        new DateTimeOffset(row.OccurredAtUtcTicks, TimeSpan.Zero));

    private static void Validate(ActivityEventFilter filter)
    {
        if (filter.Kind.HasValue && !Enum.IsDefined(filter.Kind.Value))
            throw new ArgumentOutOfRangeException(nameof(filter));
        if (filter.EntityType.HasValue && !Enum.IsDefined(filter.EntityType.Value))
            throw new ArgumentOutOfRangeException(nameof(filter));
        if (filter.Origin.HasValue && !Enum.IsDefined(filter.Origin.Value))
            throw new ArgumentOutOfRangeException(nameof(filter));
        if (filter.FromUtc.HasValue && filter.ToUtc.HasValue && filter.FromUtc > filter.ToUtc)
            throw new ArgumentException("Timeline start must not be after its end.", nameof(filter));
        if (filter.Search?.Trim().Length > 120)
            throw new ArgumentException("Timeline search cannot exceed 120 characters.", nameof(filter));
    }
}
