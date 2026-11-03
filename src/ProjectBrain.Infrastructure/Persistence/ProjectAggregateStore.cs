using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Validated project rehydration and optimistic-concurrency updates.</summary>
public sealed class ProjectAggregateStore(IDbContextFactory<ProjectBrainDbContext> factory)
{
    public async Task<SoftwareProject?> LoadAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty) throw new ArgumentException("Project ID is required.", nameof(projectId));
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Projects.AsNoTracking().SingleOrDefaultAsync(p => p.Id == projectId, cancellationToken);
        return row is null ? null : SoftwareProject.Rehydrate(
            row.Id, row.Name, row.Description, (ProjectLifecycle)row.Lifecycle, row.CreatedAtUtc, row.UpdatedAtUtc);
    }

    /// <summary>Save a domain aggregate against the timestamp observed when it was loaded.</summary>
    public async Task SaveAsync(
        SoftwareProject project,
        DateTimeOffset expectedUpdatedAtUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (expectedUpdatedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Expected timestamp must be UTC.", nameof(expectedUpdatedAtUtc));
        if (project.UpdatedAtUtc <= expectedUpdatedAtUtc)
            throw new InvalidOperationException("Project must have a newer update timestamp before saving.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Projects.SingleOrDefaultAsync(p => p.Id == project.Id, cancellationToken);
        if (row is null) throw new ProjectConcurrencyException("Project no longer exists.");
        if (row.UpdatedAtUtc != expectedUpdatedAtUtc)
            throw new ProjectConcurrencyException("Project was modified since it was loaded. Reload before retrying.");

        // EF checks original UpdatedAtUtc in UPDATE WHERE; protects against concurrent writers.
        row.Name = project.Name;
        row.Description = project.Description;
        row.Lifecycle = (int)project.Lifecycle;
        row.UpdatedAtUtc = project.UpdatedAtUtc;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ProjectConcurrencyException("Concurrent project update detected. Reload before retrying.");
        }
    }
}
