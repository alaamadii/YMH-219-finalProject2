namespace ProjectBrain.Application.Projects;

/// <summary>Immutable application read model; never expose EF tracked rows to callers.</summary>
public sealed record ProjectRecord(
    Guid Id,
    string Name,
    string Description,
    int Lifecycle,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);
