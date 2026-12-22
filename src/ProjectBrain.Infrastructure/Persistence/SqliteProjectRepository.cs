using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Short-lived context per operation. No tracking escapes Infrastructure.</summary>
public sealed partial class SqliteProjectRepository(IDbContextFactory<ProjectBrainDbContext> factory) : IProjectRepository, IProjectSetupStore
{
    public async Task AddAsync(SoftwareProject project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        await InsertAsync(project, ProjectDevelopmentPhase.Unknown, null, cancellationToken);
    }

    private async Task InsertAsync(SoftwareProject project, ProjectDevelopmentPhase phase, string? json, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Projects.Add(new ProjectRow
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            SetupJson = json,
            Lifecycle = (int)project.Lifecycle,
            CreatedAtUtc = project.CreatedAtUtc,
            UpdatedAtUtc = project.UpdatedAtUtc
        });
        db.ProjectDevelopmentPhases.Add(new ProjectDevelopmentPhaseRow
        {
            ProjectId = project.Id,
            Phase = (int)phase,
            UpdatedAtUtc = project.UpdatedAtUtc
        });
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            project.Id,
            ActivityKind.Created,
            ActivityEntityType.Project,
            project.Id,
            ActivityOrigin.UserAction,
            "Project created.",
            project.CreatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProjectRecord?> GetAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => new ProjectRecord(
                p.Id,
                p.Name,
                p.Description,
                (ProjectLifecycle)p.Lifecycle,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.Revision))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProjectRecord>> ListAsync(int limit = 100, int offset = 0, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(limit));
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Projects.AsNoTracking()
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip(offset).Take(limit)
            .Select(p => new ProjectRecord(
                p.Id,
                p.Name,
                p.Description,
                (ProjectLifecycle)p.Lifecycle,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.Revision))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProjectRecord>> SearchAsync(
        string? query,
        bool includeArchived = false,
        int limit = 100,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(limit));
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        var term = (query ?? string.Empty).Trim();
        if (term.Length > 120) throw new ArgumentException("Search text cannot exceed 120 characters.", nameof(query));

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var projects = db.Projects.AsNoTracking().AsQueryable();
        if (!includeArchived)
            projects = projects.Where(project => project.Lifecycle != (int)ProjectLifecycle.Archived);
        if (term.Length > 0)
            projects = projects.Where(project => EF.Functions.Like(project.Name, $"%{term}%"));

        return await projects
            .OrderBy(project => project.Name)
            .ThenBy(project => project.Id)
            .Skip(offset)
            .Take(limit)
            .Select(project => new ProjectRecord(
                project.Id,
                project.Name,
                project.Description,
                (ProjectLifecycle)project.Lifecycle,
                project.CreatedAtUtc,
                project.UpdatedAtUtc,
                project.Revision))
            .ToListAsync(cancellationToken);
    }
}
