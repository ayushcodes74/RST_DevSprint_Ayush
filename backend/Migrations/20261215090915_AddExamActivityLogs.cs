using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExamSphere.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddExamActivityLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExamActivityLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ExamAttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExaminationId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Details = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamActivityLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamActivityLogs_ExamAttempts_ExamAttemptId",
                        column: x => x.ExamAttemptId,
                        principalTable: "ExamAttempts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExamActivityLogs_Examinations_ExaminationId",
                        column: x => x.ExaminationId,
                        principalTable: "Examinations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExamActivityLogs_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityLogs_ExamAttemptId_EventType_OccurredAtUtc",
                table: "ExamActivityLogs",
                columns: new[] { "ExamAttemptId", "EventType", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityLogs_ExamAttemptId_OccurredAtUtc",
                table: "ExamActivityLogs",
                columns: new[] { "ExamAttemptId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityLogs_ExaminationId_StudentId_OccurredAtUtc",
                table: "ExamActivityLogs",
                columns: new[] { "ExaminationId", "StudentId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityLogs_StudentId",
                table: "ExamActivityLogs",
                column: "StudentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExamActivityLogs");
        }
    }
}
