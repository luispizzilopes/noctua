using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "OsAlertsEnabled",
                table: "InstanceSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "NotificationPreferences",
                table: "Automations",
                type: "TEXT",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<bool>(
                name: "NotificationsMutedIndefinitely",
                table: "Automations",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "NotificationsMutedUntilUtc",
                table: "Automations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Priority = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Message = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    AutomationName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    RunId = table.Column<Guid>(type: "TEXT", nullable: true),
                    LinkKind = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    SubjectRef = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    GroupKey = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Count = table.Column<int>(type: "INTEGER", nullable: false),
                    FirstAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Alert = table.Column<bool>(type: "INTEGER", nullable: false),
                    ReadAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ResolvedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_AutomationId",
                table: "Notifications",
                column: "AutomationId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_GroupKey_ReadAtUtc",
                table: "Notifications",
                columns: new[] { "GroupKey", "ReadAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_LastAtUtc",
                table: "Notifications",
                column: "LastAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_SubjectRef",
                table: "Notifications",
                column: "SubjectRef");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropColumn(
                name: "OsAlertsEnabled",
                table: "InstanceSettings");

            migrationBuilder.DropColumn(
                name: "NotificationPreferences",
                table: "Automations");

            migrationBuilder.DropColumn(
                name: "NotificationsMutedIndefinitely",
                table: "Automations");

            migrationBuilder.DropColumn(
                name: "NotificationsMutedUntilUtc",
                table: "Automations");
        }
    }
}
