using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Projects;

/// <summary>Persistence port. Implementations must enforce ID uniqueness and cancellation.</summary>
public interface IProjectRepository
{
    Task AddAsync(SoftwareProject project, CancellationToken cancellationToken = default);
    Task<ProjectRecord?> GetAsync(Guid projectId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProjectRecord>> ListAsync(int limit = 100, int offset = 0, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProjectRecord>> SearchAsync(
        string? query,
        bool includeArchived = false,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default);
}
