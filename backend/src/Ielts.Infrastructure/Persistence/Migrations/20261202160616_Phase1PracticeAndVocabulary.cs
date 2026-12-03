using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ielts.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase1PracticeAndVocabulary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VocabularyItems_Word_PartOfSpeech",
                table: "VocabularyItems");

            migrationBuilder.AddColumn<string>(
                name: "Rating",
                table: "VocabularyReviews",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "VocabularyReviews",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<List<string>>(
                name: "Antonyms",
                table: "VocabularyItems",
                type: "text[]",
                nullable: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsAcademic",
                table: "VocabularyItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "VocabularyItems",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "Synonyms",
                table: "VocabularyItems",
                type: "text[]",
                nullable: false);

            migrationBuilder.AddColumn<int>(
                name: "CorrectCount",
                table: "UserVocabulary",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstLearnedAt",
                table: "UserVocabulary",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsFavorite",
                table: "UserVocabulary",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "WrongCount",
                table: "UserVocabulary",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DailyNewWords",
                table: "UserPreferences",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Format",
                table: "Tests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Level",
                table: "Tests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Mode",
                table: "TestAttempts",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Evidence",
                table: "Questions",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VocabularyQuizAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Total = table.Column<int>(type: "integer", nullable: false),
                    Correct = table.Column<int>(type: "integer", nullable: false),
                    QuestionsJson = table.Column<string>(type: "jsonb", nullable: false),
                    AnswersJson = table.Column<string>(type: "jsonb", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VocabularyQuizAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VocabularyQuizAttempts_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyItems_OwnerUserId",
                table: "VocabularyItems",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyItems_Word_PartOfSpeech_OwnerUserId",
                table: "VocabularyItems",
                columns: new[] { "Word", "PartOfSpeech", "OwnerUserId" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_Tests_Level",
                table: "Tests",
                column: "Level");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyQuizAttempts_UserId_CreatedAt",
                table: "VocabularyQuizAttempts",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_VocabularyItems_AspNetUsers_OwnerUserId",
                table: "VocabularyItems",
                column: "OwnerUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_VocabularyItems_AspNetUsers_OwnerUserId",
                table: "VocabularyItems");

            migrationBuilder.DropTable(
                name: "VocabularyQuizAttempts");

            migrationBuilder.DropIndex(
                name: "IX_VocabularyItems_OwnerUserId",
                table: "VocabularyItems");

            migrationBuilder.DropIndex(
                name: "IX_VocabularyItems_Word_PartOfSpeech_OwnerUserId",
                table: "VocabularyItems");

            migrationBuilder.DropIndex(
                name: "IX_Tests_Level",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "VocabularyReviews");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "VocabularyReviews");

            migrationBuilder.DropColumn(
                name: "Antonyms",
                table: "VocabularyItems");

            migrationBuilder.DropColumn(
                name: "IsAcademic",
                table: "VocabularyItems");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "VocabularyItems");

            migrationBuilder.DropColumn(
                name: "Synonyms",
                table: "VocabularyItems");

            migrationBuilder.DropColumn(
                name: "CorrectCount",
                table: "UserVocabulary");

            migrationBuilder.DropColumn(
                name: "FirstLearnedAt",
                table: "UserVocabulary");

            migrationBuilder.DropColumn(
                name: "IsFavorite",
                table: "UserVocabulary");

            migrationBuilder.DropColumn(
                name: "WrongCount",
                table: "UserVocabulary");

            migrationBuilder.DropColumn(
                name: "DailyNewWords",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "Format",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "Level",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "Mode",
                table: "TestAttempts");

            migrationBuilder.DropColumn(
                name: "Evidence",
                table: "Questions");

            migrationBuilder.CreateIndex(
                name: "IX_VocabularyItems_Word_PartOfSpeech",
                table: "VocabularyItems",
                columns: new[] { "Word", "PartOfSpeech" },
                unique: true);
        }
    }
}
