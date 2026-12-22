using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ProjectBrain.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ProjectBrainDbContext))]
[Migration("20261221030000_AddMemoryMetadata")]
public sealed class AddMemoryMetadata : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("MemoryJson", "knowledge", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<string>("MemoryJson", "decisions", type: "TEXT", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("MemoryJson", "knowledge");
        migrationBuilder.DropColumn("MemoryJson", "decisions");
    }
}
