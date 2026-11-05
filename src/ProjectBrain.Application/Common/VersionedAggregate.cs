namespace ProjectBrain.Application.Common;

/// <summary>
/// A validated aggregate together with the database revision that must be supplied
/// for the next optimistic-concurrency update.
/// </summary>
public sealed record VersionedAggregate<T> where T : class
{
    public VersionedAggregate(T aggregate, long revision)
    {
        Aggregate = aggregate ?? throw new ArgumentNullException(nameof(aggregate));
        Revision = revision > 0
            ? revision
            : throw new ArgumentOutOfRangeException(nameof(revision), "Revision must be positive.");
    }

    public T Aggregate { get; }

    public long Revision { get; }
}
