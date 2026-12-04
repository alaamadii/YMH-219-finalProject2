using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectBrain.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityTimeline : Migration
    {
        private static readonly string[] EntityIndexColumns = ["ProjectId", "EntityType", "RelatedEntityId"];
        private static readonly string[] TimelineIndexColumns = ["ProjectId", "OccurredAtUtcTicks"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "activity_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    EntityType = table.Column<int>(type: "INTEGER", nullable: false),
                    RelatedEntityId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Origin = table.Column<int>(type: "INTEGER", nullable: false),
                    Summary = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    OccurredAtUtcTicks = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_events", x => x.Id);
                    table.CheckConstraint("ck_activity_entity_type", "EntityType BETWEEN 0 AND 7");
                    table.CheckConstraint("ck_activity_kind", "Kind BETWEEN 0 AND 4");
                    table.CheckConstraint("ck_activity_origin", "Origin BETWEEN 0 AND 1");
                    table.CheckConstraint("ck_activity_summary", "length(trim(Summary)) BETWEEN 1 AND 500");
                    table.ForeignKey(
                        name: "FK_activity_events_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_activity_events_ProjectId_EntityType_RelatedEntityId",
                table: "activity_events",
                columns: EntityIndexColumns);

            migrationBuilder.CreateIndex(
                name: "IX_activity_events_ProjectId_OccurredAtUtcTicks",
                table: "activity_events",
                columns: TimelineIndexColumns);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activity_events");
        }
    }
}
