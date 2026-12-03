using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectBrain.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteProjectContentPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Revision",
                table: "milestones",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<long>(
                name: "Revision",
                table: "knowledge",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<long>(
                name: "Revision",
                table: "decisions",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddCheckConstraint(
                name: "ck_milestone_revision",
                table: "milestones",
                sql: "Revision > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_knowledge_revision",
                table: "knowledge",
                sql: "Revision > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_decision_revision",
                table: "decisions",
                sql: "Revision > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_milestone_revision",
                table: "milestones");

            migrationBuilder.DropCheckConstraint(
                name: "ck_knowledge_revision",
                table: "knowledge");

            migrationBuilder.DropCheckConstraint(
                name: "ck_decision_revision",
                table: "decisions");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "milestones");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "knowledge");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "decisions");
        }
    }
}
