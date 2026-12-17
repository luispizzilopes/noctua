using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRetentionMarkers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LogPurgedAtUtc",
                table: "Runs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BudgetNotifiedDay",
                table: "Automations",
                type: "TEXT",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BudgetNotifiedMonth",
                table: "Automations",
                type: "TEXT",
                maxLength: 6,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StepRuns_FinishedAtUtc",
                table: "StepRuns",
                column: "FinishedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Runs_FinishedAtUtc",
                table: "Runs",
                column: "FinishedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StepRuns_FinishedAtUtc",
                table: "StepRuns");

            migrationBuilder.DropIndex(
                name: "IX_Runs_FinishedAtUtc",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "LogPurgedAtUtc",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "BudgetNotifiedDay",
                table: "Automations");

            migrationBuilder.DropColumn(
                name: "BudgetNotifiedMonth",
                table: "Automations");
        }
    }
}
