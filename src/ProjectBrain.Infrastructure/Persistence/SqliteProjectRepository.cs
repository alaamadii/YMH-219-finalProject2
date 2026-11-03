using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Short-lived context per operation. No tracking escapes Infrastructure.</summary>
public sealed class SqliteProjectRepository(IDbContextFactory<ProjectBrainDbContext> factory) : IProjectRepository
{
    public async Task AddAsync(SoftwareProject project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Projects.Add(new ProjectRow
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            Lifecycle = (int)project.Lifecycle,
            CreatedAtUtc = project.CreatedAtUtc,
            UpdatedAtUtc = project.UpdatedAtUtc
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProjectRecord?> GetAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => new ProjectRecord(p.Id, p.Name, p.Description, p.Lifecycle, p.CreatedAtUtc, p.UpdatedAtUtc))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProjectRecord>> ListAsync(int limit = 100, int offset = 0, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(limit));
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Projects.AsNoTracking()
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip(offset).Take(limit)
            .Select(p => new ProjectRecord(p.Id, p.Name, p.Description, p.Lifecycle, p.CreatedAtUtc, p.UpdatedAtUtc))
            .ToListAsync(cancellationToken);
    }
}
