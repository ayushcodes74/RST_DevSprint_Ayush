using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExamSphere.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMonitoringReviewAndCameraFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RequireCameraMonitoring",
                table: "Examinations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ClientEventId",
                table: "ExamActivityLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationSeconds",
                table: "ExamActivityLogs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                table: "ExamActivityLogs",
                type: "character varying(25)",
                maxLength: 25,
                nullable: false,
                defaultValue: "Unreviewed");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAtUtc",
                table: "ExamActivityLogs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByUserId",
                table: "ExamActivityLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewerNotes",
                table: "ExamActivityLogs",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExamActivityReviewAudits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamActivityLogId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreviousStatus = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    NewStatus = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamActivityReviewAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamActivityReviewAudits_ExamActivityLogs_ExamActivityLogId",
                        column: x => x.ExamActivityLogId,
                        principalTable: "ExamActivityLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExamActivityReviewAudits_Users_ReviewerUserId",
                        column: x => x.ReviewerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityLogs_ExamAttemptId_ClientEventId",
                table: "ExamActivityLogs",
                columns: new[] { "ExamAttemptId", "ClientEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityLogs_ReviewedByUserId",
                table: "ExamActivityLogs",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityReviewAudits_ExamActivityLogId_ReviewedAtUtc",
                table: "ExamActivityReviewAudits",
                columns: new[] { "ExamActivityLogId", "ReviewedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityReviewAudits_ReviewerUserId",
                table: "ExamActivityReviewAudits",
                column: "ReviewerUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ExamActivityLogs_Users_ReviewedByUserId",
                table: "ExamActivityLogs",
                column: "ReviewedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExamActivityLogs_Users_ReviewedByUserId",
                table: "ExamActivityLogs");

            migrationBuilder.DropTable(
                name: "ExamActivityReviewAudits");

            migrationBuilder.DropIndex(
                name: "IX_ExamActivityLogs_ExamAttemptId_ClientEventId",
                table: "ExamActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ExamActivityLogs_ReviewedByUserId",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "RequireCameraMonitoring",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "ClientEventId",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "DurationSeconds",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "ReviewedAtUtc",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "ReviewerNotes",
                table: "ExamActivityLogs");
        }
    }
}
