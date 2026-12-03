using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ielts.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase2Writing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WritingPrompts_TaskType",
                table: "WritingPrompts");

            migrationBuilder.AddColumn<List<string>>(
                name: "Guidance",
                table: "WritingPrompts",
                type: "text[]",
                nullable: false);

            migrationBuilder.AddColumn<string>(
                name: "Level",
                table: "WritingPrompts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<List<string>>(
                name: "UsefulPhrases",
                table: "WritingPrompts",
                type: "text[]",
                nullable: false);

            migrationBuilder.AddColumn<string>(
                name: "GrammarJson",
                table: "WritingEvaluations",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PlanJson",
                table: "WritingEvaluations",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "StructureJson",
                table: "WritingEvaluations",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "VocabularyJson",
                table: "WritingEvaluations",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "WritingTutorMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Content = table.Column<string>(type: "text", nullable: false),
                    Sentence = table.Column<string>(type: "text", nullable: true),
                    IsDemo = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WritingTutorMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WritingTutorMessages_WritingSubmissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "WritingSubmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WritingPrompts_Level_TaskType",
                table: "WritingPrompts",
                columns: new[] { "Level", "TaskType" });

            migrationBuilder.CreateIndex(
                name: "IX_WritingTutorMessages_SubmissionId_CreatedAt",
                table: "WritingTutorMessages",
                columns: new[] { "SubmissionId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WritingTutorMessages");

            migrationBuilder.DropIndex(
                name: "IX_WritingPrompts_Level_TaskType",
                table: "WritingPrompts");

            migrationBuilder.DropColumn(
                name: "Guidance",
                table: "WritingPrompts");

            migrationBuilder.DropColumn(
                name: "Level",
                table: "WritingPrompts");

            migrationBuilder.DropColumn(
                name: "UsefulPhrases",
                table: "WritingPrompts");

            migrationBuilder.DropColumn(
                name: "GrammarJson",
                table: "WritingEvaluations");

            migrationBuilder.DropColumn(
                name: "PlanJson",
                table: "WritingEvaluations");

            migrationBuilder.DropColumn(
                name: "StructureJson",
                table: "WritingEvaluations");

            migrationBuilder.DropColumn(
                name: "VocabularyJson",
                table: "WritingEvaluations");

            migrationBuilder.CreateIndex(
                name: "IX_WritingPrompts_TaskType",
                table: "WritingPrompts",
                column: "TaskType");
        }
    }
}
