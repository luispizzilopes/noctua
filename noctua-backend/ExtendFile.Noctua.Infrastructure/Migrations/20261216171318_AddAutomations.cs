using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAutomations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Automations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE"),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Variables = table.Column<string>(type: "TEXT", nullable: false),
                    ModelProfileId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DestinationKind = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    DestinationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    TaskCreationMode = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    MissedRunPolicy = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    OverlapPolicy = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Priority = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ApprovalDeadlineHours = table.Column<int>(type: "INTEGER", nullable: true),
                    MaxRunsPerDay = table.Column<int>(type: "INTEGER", nullable: true),
                    MaxCostPerMonth = table.Column<decimal>(type: "TEXT", nullable: true),
                    CreateTaskWhenNoAction = table.Column<bool>(type: "INTEGER", nullable: false),
                    CurrentVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    EverActivated = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Automations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AutomationEntryColumns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    State = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    ColumnId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationEntryColumns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AutomationEntryColumns_Automations_AutomationId",
                        column: x => x.AutomationId,
                        principalTable: "Automations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AutomationTags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Value = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false, collation: "NOCASE"),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationTags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AutomationTags_Automations_AutomationId",
                        column: x => x.AutomationId,
                        principalTable: "Automations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AutomationVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Number = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SnapshotJson = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AutomationVersions_Automations_AutomationId",
                        column: x => x.AutomationId,
                        principalTable: "Automations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StepLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FromStepId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ToStepId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Order = table.Column<int>(type: "INTEGER", nullable: false),
                    Condition = table.Column<string>(type: "TEXT", nullable: true),
                    Timing = table.Column<string>(type: "TEXT", nullable: true),
                    RequiresApproval = table.Column<bool>(type: "INTEGER", nullable: false),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StepLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StepLinks_Automations_AutomationId",
                        column: x => x.AutomationId,
                        principalTable: "Automations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Steps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Instruction = table.Column<string>(type: "TEXT", nullable: false),
                    ActionType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ModelProfileId = table.Column<Guid>(type: "TEXT", nullable: true),
                    WorkspaceId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Permissions = table.Column<string>(type: "TEXT", nullable: false),
                    MaxDurationMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxRetries = table.Column<int>(type: "INTEGER", nullable: true),
                    ReturnFields = table.Column<string>(type: "TEXT", nullable: false),
                    ContextFiles = table.Column<string>(type: "TEXT", nullable: false),
                    DestinationKind = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    DestinationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Optional = table.Column<bool>(type: "INTEGER", nullable: false),
                    Repeat = table.Column<string>(type: "TEXT", nullable: true),
                    Unrestricted = table.Column<bool>(type: "INTEGER", nullable: false),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Steps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Steps_Automations_AutomationId",
                        column: x => x.AutomationId,
                        principalTable: "Automations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Triggers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    SourceAutomationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Schedule = table.Column<string>(type: "TEXT", nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndsAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MaxRuns = table.Column<int>(type: "INTEGER", nullable: true),
                    TimeZoneId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    AutomationId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Triggers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Triggers_Automations_AutomationId",
                        column: x => x.AutomationId,
                        principalTable: "Automations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationEntryColumns_AutomationId",
                table: "AutomationEntryColumns",
                column: "AutomationId");

            migrationBuilder.CreateIndex(
                name: "IX_AutomationEntryColumns_ColumnId",
                table: "AutomationEntryColumns",
                column: "ColumnId");

            migrationBuilder.CreateIndex(
                name: "IX_Automations_Name",
                table: "Automations",
                column: "Name",
                unique: true,
                filter: "\"DeletedAtUtc\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Automations_Status",
                table: "Automations",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_AutomationTags_AutomationId_Value",
                table: "AutomationTags",
                columns: new[] { "AutomationId", "Value" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AutomationTags_Value",
                table: "AutomationTags",
                column: "Value");

            migrationBuilder.CreateIndex(
                name: "IX_AutomationVersions_AutomationId_Number",
                table: "AutomationVersions",
                columns: new[] { "AutomationId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StepLinks_AutomationId",
                table: "StepLinks",
                column: "AutomationId");

            migrationBuilder.CreateIndex(
                name: "IX_StepLinks_FromStepId",
                table: "StepLinks",
                column: "FromStepId");

            migrationBuilder.CreateIndex(
                name: "IX_Steps_AutomationId",
                table: "Steps",
                column: "AutomationId");

            migrationBuilder.CreateIndex(
                name: "IX_Steps_DestinationId",
                table: "Steps",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Steps_ModelProfileId",
                table: "Steps",
                column: "ModelProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_Steps_WorkspaceId",
                table: "Steps",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_Triggers_AutomationId",
                table: "Triggers",
                column: "AutomationId");

            migrationBuilder.CreateIndex(
                name: "IX_Triggers_SourceAutomationId",
                table: "Triggers",
                column: "SourceAutomationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AutomationEntryColumns");

            migrationBuilder.DropTable(
                name: "AutomationTags");

            migrationBuilder.DropTable(
                name: "AutomationVersions");

            migrationBuilder.DropTable(
                name: "StepLinks");

            migrationBuilder.DropTable(
                name: "Steps");

            migrationBuilder.DropTable(
                name: "Triggers");

            migrationBuilder.DropTable(
                name: "Automations");
        }
    }
}
