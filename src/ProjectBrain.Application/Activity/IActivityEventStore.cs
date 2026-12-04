using ProjectBrain.Domain.Activity;

namespace ProjectBrain.Application.Activity;

public sealed record ActivityEventFilter(
    ActivityKind? Kind = null,
    ActivityEntityType? EntityType = null,
    ActivityOrigin? Origin = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    string? Search = null);

public interface IActivityEventStore
{
    Task<IReadOnlyList<ActivityEvent>> ListAsync(
        Guid projectId,
        ActivityEventFilter? filter = null,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);
}
