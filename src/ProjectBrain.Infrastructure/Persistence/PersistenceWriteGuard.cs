using Microsoft.EntityFrameworkCore;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

internal static class PersistenceWriteGuard
{
    public static async Task EnsureWritableProjectAsync(
        ProjectBrainDbContext db,
        Guid projectId,
        CancellationToken cancellationToken)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        var lifecycle = await db.Projects.AsNoTracking()
            .Where(project => project.Id == projectId)
            .Select(project => (int?)project.Lifecycle)
            .SingleOrDefaultAsync(cancellationToken);
        if (lifecycle is null)
            throw new InvalidOperationException("Project does not exist.");
        if (lifecycle == (int)ProjectLifecycle.Archived)
            throw new InvalidOperationException("Archived projects cannot be changed.");
    }

    public static void ValidatePage(Guid projectId, int limit, int offset)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        if (limit is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(limit));
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
    }

    public static long NextRevision(long expectedRevision)
    {
        if (expectedRevision <= 0 || expectedRevision == long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(expectedRevision));
        return expectedRevision + 1;
    }
}
