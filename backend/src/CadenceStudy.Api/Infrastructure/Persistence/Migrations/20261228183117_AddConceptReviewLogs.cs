using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadenceStudy.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConceptReviewLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConceptReviewLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudyConceptId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuizSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MasteryProbability = table.Column<double>(type: "REAL", nullable: false),
                    DerivedQualityScore = table.Column<int>(type: "INTEGER", nullable: false),
                    IsMasteredAfter = table.Column<bool>(type: "INTEGER", nullable: false),
                    PreviousIntervalDays = table.Column<int>(type: "INTEGER", nullable: false),
                    NewIntervalDays = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousEaseFactor = table.Column<double>(type: "REAL", nullable: false),
                    NewEaseFactor = table.Column<double>(type: "REAL", nullable: false),
                    NextReviewDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptReviewLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConceptReviewLogs_QuizSessions_QuizSessionId",
                        column: x => x.QuizSessionId,
                        principalTable: "QuizSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConceptReviewLogs_StudyConcepts_StudyConceptId",
                        column: x => x.StudyConceptId,
                        principalTable: "StudyConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConceptReviewLogs_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConceptReviewLogs_QuizSessionId",
                table: "ConceptReviewLogs",
                column: "QuizSessionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConceptReviewLogs_StudyConceptId",
                table: "ConceptReviewLogs",
                column: "StudyConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_ConceptReviewLogs_UserId",
                table: "ConceptReviewLogs",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConceptReviewLogs");
        }
    }
}
