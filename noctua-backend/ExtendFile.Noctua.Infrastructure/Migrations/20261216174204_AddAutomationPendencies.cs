using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAutomationPendencies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AuthorName",
                table: "InstanceSettings",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AutomationPendencies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Expects = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    StepKeys = table.Column<string>(type: "TEXT", nullable: false),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationPendencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AutomationPendencies_Automations_AutomationId",
                        column: x => x.AutomationId,
                        principalTable: "Automations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationPendencies_AutomationId",
                table: "AutomationPendencies",
                column: "AutomationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AutomationPendencies");

            migrationBuilder.DropColumn(
                name: "AuthorName",
                table: "InstanceSettings");
        }
    }
}
