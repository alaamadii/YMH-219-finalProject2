using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectBrain.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContentSoftArchive : Migration
    {
        private static readonly string[] ProjectArchiveColumns = ["ProjectId", "ArchivedAtUtcTicks"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ArchivedAtUtcTicks",
                table: "tasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ArchivedAtUtcTicks",
                table: "milestones",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ArchivedAtUtcTicks",
                table: "knowledge",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ArchivedAtUtcTicks",
                table: "evidence",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ArchivedAtUtcTicks",
                table: "decisions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_tasks_ProjectId_ArchivedAtUtcTicks",
                table: "tasks",
                columns: ProjectArchiveColumns);

            migrationBuilder.AddCheckConstraint(
                name: "ck_task_archived",
                table: "tasks",
                sql: "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");

            migrationBuilder.CreateIndex(
                name: "IX_milestones_ProjectId_ArchivedAtUtcTicks",
                table: "milestones",
                columns: ProjectArchiveColumns);

            migrationBuilder.AddCheckConstraint(
                name: "ck_milestone_archived",
                table: "milestones",
                sql: "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");

            migrationBuilder.CreateIndex(
                name: "IX_knowledge_ProjectId_ArchivedAtUtcTicks",
                table: "knowledge",
                columns: ProjectArchiveColumns);

            migrationBuilder.AddCheckConstraint(
                name: "ck_knowledge_archived",
                table: "knowledge",
                sql: "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");

            migrationBuilder.CreateIndex(
                name: "IX_evidence_ProjectId_ArchivedAtUtcTicks",
                table: "evidence",
                columns: ProjectArchiveColumns);

            migrationBuilder.AddCheckConstraint(
                name: "ck_evidence_archived",
                table: "evidence",
                sql: "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");

            migrationBuilder.CreateIndex(
                name: "IX_decisions_ProjectId_ArchivedAtUtcTicks",
                table: "decisions",
                columns: ProjectArchiveColumns);

            migrationBuilder.AddCheckConstraint(
                name: "ck_decision_archived",
                table: "decisions",
                sql: "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tasks_ProjectId_ArchivedAtUtcTicks",
                table: "tasks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_task_archived",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "IX_milestones_ProjectId_ArchivedAtUtcTicks",
                table: "milestones");

            migrationBuilder.DropCheckConstraint(
                name: "ck_milestone_archived",
                table: "milestones");

            migrationBuilder.DropIndex(
                name: "IX_knowledge_ProjectId_ArchivedAtUtcTicks",
                table: "knowledge");

            migrationBuilder.DropCheckConstraint(
                name: "ck_knowledge_archived",
                table: "knowledge");

            migrationBuilder.DropIndex(
                name: "IX_evidence_ProjectId_ArchivedAtUtcTicks",
                table: "evidence");

            migrationBuilder.DropCheckConstraint(
                name: "ck_evidence_archived",
                table: "evidence");

            migrationBuilder.DropIndex(
                name: "IX_decisions_ProjectId_ArchivedAtUtcTicks",
                table: "decisions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_decision_archived",
                table: "decisions");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtcTicks",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtcTicks",
                table: "milestones");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtcTicks",
                table: "knowledge");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtcTicks",
                table: "evidence");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtcTicks",
                table: "decisions");
        }
    }
}
