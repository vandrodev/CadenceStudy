using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadenceStudy.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudyPlanOwnershipAndMvpFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DailyMinutes",
                table: "StudyPlans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<string>(
                name: "Goal",
                table: "StudyPlans",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Subject",
                table: "StudyPlans",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                table: "StudyPlans",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                table: "StudyPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudyPlans_UserId",
                table: "StudyPlans",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_StudyPlans_Users_UserId",
                table: "StudyPlans",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StudyPlans_Users_UserId",
                table: "StudyPlans");

            migrationBuilder.DropIndex(
                name: "IX_StudyPlans_UserId",
                table: "StudyPlans");

            migrationBuilder.DropColumn(
                name: "DailyMinutes",
                table: "StudyPlans");

            migrationBuilder.DropColumn(
                name: "Goal",
                table: "StudyPlans");

            migrationBuilder.DropColumn(
                name: "Subject",
                table: "StudyPlans");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "StudyPlans");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "StudyPlans");
        }
    }
}
