using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTriggerState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AnchorUtc",
                table: "Triggers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ConsecutiveMisses",
                table: "Triggers",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "Disabled",
                table: "Triggers",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "FireCount",
                table: "Triggers",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastEvaluatedAtUtc",
                table: "Triggers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastFiredAtUtc",
                table: "Triggers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OriginRunId",
                table: "Runs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TriggerId",
                table: "Runs",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnchorUtc",
                table: "Triggers");

            migrationBuilder.DropColumn(
                name: "ConsecutiveMisses",
                table: "Triggers");

            migrationBuilder.DropColumn(
                name: "Disabled",
                table: "Triggers");

            migrationBuilder.DropColumn(
                name: "FireCount",
                table: "Triggers");

            migrationBuilder.DropColumn(
                name: "LastEvaluatedAtUtc",
                table: "Triggers");

            migrationBuilder.DropColumn(
                name: "LastFiredAtUtc",
                table: "Triggers");

            migrationBuilder.DropColumn(
                name: "OriginRunId",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "TriggerId",
                table: "Runs");
        }
    }
}
