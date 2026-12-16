using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInstanceAccessAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccessTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TokenHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessTokens", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InstanceSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TimeZoneId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    SetupCompletedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DailyDigest_DestinationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DailyDigest_DestinationKind = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    DailyDigest_Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    DailyDigest_Time = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    Limits_ApprovalDeadlineHours = table.Column<int>(type: "INTEGER", nullable: false),
                    Limits_FailuresToSuspend = table.Column<int>(type: "INTEGER", nullable: false),
                    Limits_MaxConcurrentRuns = table.Column<int>(type: "INTEGER", nullable: false),
                    Limits_MaxItemsPerRepeat = table.Column<int>(type: "INTEGER", nullable: false),
                    Limits_MaxRedoCount = table.Column<int>(type: "INTEGER", nullable: false),
                    Limits_MaxRetries = table.Column<int>(type: "INTEGER", nullable: false),
                    Limits_MinIntervalMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    QuietHours_Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    QuietHours_End = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    QuietHours_Start = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    Retention_LogDays = table.Column<int>(type: "INTEGER", nullable: false),
                    Retention_NotificationDays = table.Column<int>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstanceSettings", x => x.Id);
                });

            // Linha única com os valores padrão (SettingsDefaults no momento desta migration).
            // Valores inline de propósito: uma migration é um retrato do passado e não acompanha
            // mudanças futuras nas constantes.
            migrationBuilder.InsertData(
                table: "InstanceSettings",
                columns: new[]
                {
                    "Id", "TimeZoneId", "Version",
                    "Limits_MinIntervalMinutes", "Limits_MaxConcurrentRuns", "Limits_MaxRetries",
                    "Limits_FailuresToSuspend", "Limits_MaxItemsPerRepeat", "Limits_MaxRedoCount",
                    "Limits_ApprovalDeadlineHours",
                    "Retention_LogDays", "Retention_NotificationDays",
                    "QuietHours_Enabled", "QuietHours_Start", "QuietHours_End",
                    "DailyDigest_Enabled", "DailyDigest_Time"
                },
                values: new object[]
                {
                    new Guid("00000000-0000-0000-0000-000000000001"), "UTC", 0L,
                    5, 2, 3,
                    5, 5, 3,
                    24,
                    90, 30,
                    false, new TimeOnly(23, 0), new TimeOnly(7, 0),
                    false, new TimeOnly(8, 0)
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccessTokens_TokenHash",
                table: "AccessTokens",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccessTokens");

            migrationBuilder.DropTable(
                name: "InstanceSettings");
        }
    }
}
