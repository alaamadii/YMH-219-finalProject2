using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectBrain.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddKnowledgeTags : Migration
    {
        private static readonly string[] KnowledgeKeyColumns = ["ProjectId", "Id"];
        private static readonly string[] TagSearchColumns = ["ProjectId", "Name"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_knowledge_ProjectId_Id",
                table: "knowledge",
                columns: KnowledgeKeyColumns);

            migrationBuilder.CreateTable(
                name: "knowledge_tags",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                    KnowledgeId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_knowledge_tags", x => new { x.ProjectId, x.KnowledgeId, x.Name });
                    table.CheckConstraint("ck_knowledge_tag_name", "length(Name) BETWEEN 1 AND 40 AND Name = lower(trim(Name))");
                    table.ForeignKey(
                        name: "FK_knowledge_tags_knowledge_ProjectId_KnowledgeId",
                        columns: x => new { x.ProjectId, x.KnowledgeId },
                        principalTable: "knowledge",
                        principalColumns: KnowledgeKeyColumns,
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_knowledge_tags_ProjectId_Name",
                table: "knowledge_tags",
                columns: TagSearchColumns);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "knowledge_tags");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_knowledge_ProjectId_Id",
                table: "knowledge");
        }
    }
}
