using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectBrain.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectDevelopmentPhase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "project_development_phases",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Phase = table.Column<int>(type: "INTEGER", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Revision = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_development_phases", x => x.ProjectId);
                    table.CheckConstraint("ck_project_development_phase", "Phase BETWEEN 0 AND 4");
                    table.CheckConstraint("ck_project_development_phase_revision", "Revision > 0");
                    table.ForeignKey(
                        name: "FK_project_development_phases_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "project_development_phases");
        }
    }
}
