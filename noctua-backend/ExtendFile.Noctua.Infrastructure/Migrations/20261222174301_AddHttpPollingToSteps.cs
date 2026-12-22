using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHttpPollingToSteps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Polling",
                table: "Steps",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Poll",
                table: "StepRuns",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WaitReason",
                table: "Runs",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StepPollAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StepRunId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Number = table.Column<int>(type: "INTEGER", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DurationMs = table.Column<long>(type: "INTEGER", nullable: false),
                    HttpStatus = table.Column<int>(type: "INTEGER", nullable: true),
                    Result = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Manual = table.Column<bool>(type: "INTEGER", nullable: false),
                    ManualBy = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Summary = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    RunId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StepPollAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StepPollAttempts_Runs_RunId",
                        column: x => x.RunId,
                        principalTable: "Runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Runs_WaitReason_ResumeAtUtc",
                table: "Runs",
                columns: new[] { "WaitReason", "ResumeAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StepPollAttempts_RunId",
                table: "StepPollAttempts",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_StepPollAttempts_StepRunId_Number",
                table: "StepPollAttempts",
                columns: new[] { "StepRunId", "Number" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StepPollAttempts");

            migrationBuilder.DropIndex(
                name: "IX_Runs_WaitReason_ResumeAtUtc",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "Polling",
                table: "Steps");

            migrationBuilder.DropColumn(
                name: "Poll",
                table: "StepRuns");

            migrationBuilder.DropColumn(
                name: "WaitReason",
                table: "Runs");
        }
    }
}
