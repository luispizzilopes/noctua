using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddResultDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Content_Recurrences",
                table: "TodoItems",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "DedupKey",
                table: "TodoItems",
                type: "TEXT",
                maxLength: 2200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryWarnings",
                table: "Runs",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "ResultJson",
                table: "Runs",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Content_Recurrences",
                table: "Cards",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "DedupKey",
                table: "Cards",
                type: "TEXT",
                maxLength: 2200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ItemSourceField",
                table: "Automations",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ItemSourceStepKey",
                table: "Automations",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RunTaskLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RunId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LinkKey = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    TaskKind = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    TaskId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContainerId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RunTaskLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RunTaskLinks_Runs_RunId",
                        column: x => x.RunId,
                        principalTable: "Runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TodoItems_DedupKey",
                table: "TodoItems",
                column: "DedupKey");

            migrationBuilder.CreateIndex(
                name: "IX_Cards_DedupKey",
                table: "Cards",
                column: "DedupKey");

            migrationBuilder.CreateIndex(
                name: "IX_RunTaskLinks_RunId_LinkKey",
                table: "RunTaskLinks",
                columns: new[] { "RunId", "LinkKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RunTaskLinks_TaskKind_TaskId",
                table: "RunTaskLinks",
                columns: new[] { "TaskKind", "TaskId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RunTaskLinks");

            migrationBuilder.DropIndex(
                name: "IX_TodoItems_DedupKey",
                table: "TodoItems");

            migrationBuilder.DropIndex(
                name: "IX_Cards_DedupKey",
                table: "Cards");

            migrationBuilder.DropColumn(
                name: "Content_Recurrences",
                table: "TodoItems");

            migrationBuilder.DropColumn(
                name: "DedupKey",
                table: "TodoItems");

            migrationBuilder.DropColumn(
                name: "DeliveryWarnings",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "ResultJson",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "Content_Recurrences",
                table: "Cards");

            migrationBuilder.DropColumn(
                name: "DedupKey",
                table: "Cards");

            migrationBuilder.DropColumn(
                name: "ItemSourceField",
                table: "Automations");

            migrationBuilder.DropColumn(
                name: "ItemSourceStepKey",
                table: "Automations");
        }
    }
}
