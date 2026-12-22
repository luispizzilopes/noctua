using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddApprovalPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovalPolicy",
                table: "StepLinks",
                type: "TEXT",
                nullable: false,
                defaultValue: "{\"onExpire\":\"Expire\",\"maxExtensions\":3}");

            migrationBuilder.AddColumn<int>(
                name: "ExtensionCount",
                table: "Approvals",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MaxExtensions",
                table: "Approvals",
                type: "INTEGER",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<string>(
                name: "OnExpire",
                table: "Approvals",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Expire");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovalPolicy",
                table: "StepLinks");

            migrationBuilder.DropColumn(
                name: "ExtensionCount",
                table: "Approvals");

            migrationBuilder.DropColumn(
                name: "MaxExtensions",
                table: "Approvals");

            migrationBuilder.DropColumn(
                name: "OnExpire",
                table: "Approvals");
        }
    }
}
