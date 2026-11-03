using Microsoft.EntityFrameworkCore;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Factory for local SQLite repository operations; startup must initialize migrations first.</summary>
public sealed class ProjectBrainContextFactory(string databasePath) : IDbContextFactory<ProjectBrainDbContext>
{
    private readonly DbContextOptions<ProjectBrainDbContext> _options = LocalDatabase.Options(databasePath);

    public ProjectBrainDbContext CreateDbContext() => new(_options);

    public Task<ProjectBrainDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateDbContext());
    }
}
