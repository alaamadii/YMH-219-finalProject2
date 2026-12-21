using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProjectBrain.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ProjectBrainDbContext))]
[Migration("20261221020000_AddTaskPlan")]
public sealed class AddTaskPlan : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>("PlanJson", "tasks", type: "TEXT", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("PlanJson", "tasks");
}
