using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectBrain.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenPersistenceModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_task_block",
                table: "tasks");

            migrationBuilder.AddColumn<long>(
                name: "Revision",
                table: "tasks",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<long>(
                name: "Revision",
                table: "projects",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddCheckConstraint(
                name: "ck_task_block",
                table: "tasks",
                sql: "(Status = 2 AND BlockReason IS NOT NULL AND length(trim(BlockReason)) BETWEEN 1 AND 1000) OR (Status <> 2 AND BlockReason IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_task_description",
                table: "tasks",
                sql: "length(Description) <= 4000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_task_revision",
                table: "tasks",
                sql: "Revision > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_project_description",
                table: "projects",
                sql: "length(Description) <= 2000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_project_revision",
                table: "projects",
                sql: "Revision > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_milestone_description",
                table: "milestones",
                sql: "length(Description) <= 2000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_knowledge_content",
                table: "knowledge",
                sql: "length(trim(Content)) BETWEEN 1 AND 12000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_evidence_label",
                table: "evidence",
                sql: "length(trim(Label)) BETWEEN 1 AND 160");

            migrationBuilder.AddCheckConstraint(
                name: "ck_evidence_url",
                table: "evidence",
                sql: "length(Url) BETWEEN 1 AND 2048");

            migrationBuilder.AddCheckConstraint(
                name: "ck_decision_alternatives",
                table: "decisions",
                sql: "length(Alternatives) <= 4000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_decision_consequences",
                table: "decisions",
                sql: "length(Consequences) <= 4000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_decision_context",
                table: "decisions",
                sql: "length(trim(Context)) BETWEEN 1 AND 4000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_decision_rationale",
                table: "decisions",
                sql: "length(trim(Rationale)) BETWEEN 1 AND 4000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_decision_title",
                table: "decisions",
                sql: "length(trim(Title)) BETWEEN 1 AND 160");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_task_block",
                table: "tasks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_task_description",
                table: "tasks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_task_revision",
                table: "tasks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_project_description",
                table: "projects");

            migrationBuilder.DropCheckConstraint(
                name: "ck_project_revision",
                table: "projects");

            migrationBuilder.DropCheckConstraint(
                name: "ck_milestone_description",
                table: "milestones");

            migrationBuilder.DropCheckConstraint(
                name: "ck_knowledge_content",
                table: "knowledge");

            migrationBuilder.DropCheckConstraint(
                name: "ck_evidence_label",
                table: "evidence");

            migrationBuilder.DropCheckConstraint(
                name: "ck_evidence_url",
                table: "evidence");

            migrationBuilder.DropCheckConstraint(
                name: "ck_decision_alternatives",
                table: "decisions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_decision_consequences",
                table: "decisions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_decision_context",
                table: "decisions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_decision_rationale",
                table: "decisions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_decision_title",
                table: "decisions");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "projects");

            migrationBuilder.AddCheckConstraint(
                name: "ck_task_block",
                table: "tasks",
                sql: "Status <> 2 OR (BlockReason IS NOT NULL AND length(trim(BlockReason)) > 0)");
        }
    }
}
