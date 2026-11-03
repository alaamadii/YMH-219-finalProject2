using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>EF tooling factory; never creates a database or runs migrations automatically.</summary>
public sealed class ProjectBrainDesignTimeFactory : IDesignTimeDbContextFactory<ProjectBrainDbContext>
{
    public ProjectBrainDbContext CreateDbContext(string[] args)
        => new(LocalDatabase.Options(LocalDatabase.DefaultPath));
}
