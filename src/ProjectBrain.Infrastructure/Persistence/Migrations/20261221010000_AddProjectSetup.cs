using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProjectBrain.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ProjectBrainDbContext))]
[Migration("20261221010000_AddProjectSetup")]
public sealed class AddProjectSetup : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>("SetupJson", "projects", type: "TEXT", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("SetupJson", "projects");
}
