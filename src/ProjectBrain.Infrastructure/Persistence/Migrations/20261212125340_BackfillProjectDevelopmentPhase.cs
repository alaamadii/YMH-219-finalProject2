using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectBrain.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BackfillProjectDevelopmentPhase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO project_development_phases (ProjectId, Phase, UpdatedAtUtc, Revision)
                SELECT Id, 0, UpdatedAtUtc, 1
                FROM projects
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM project_development_phases phase
                    WHERE phase.ProjectId = projects.Id
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Forward-only data migration. A compensating migration is required for rollback.
        }
    }
}
