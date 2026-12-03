using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Projects;

/// <summary>Immutable application read model; never expose EF tracked rows to callers.</summary>
public sealed record ProjectRecord(
    Guid Id,
    string Name,
    string Description,
    ProjectLifecycle Lifecycle,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    long Revision);
