using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFoldersAndTags : Migration
    {
        /// <inheritdoc />
        /// <remarks>
        /// As etiquetas viviam em AutomationTags(Id, AutomationId, Value) com Value único por automação (sem diferenciar
        /// maiúsculas). Aqui cada grafia equivalente (lower(trim(Value))) vira uma etiqueta cadastrada, com a grafia mais
        /// usada (na dúvida, a mais antiga) como nome exibido, e a ligação passa a apontar para ela. O SQLite só minusculiza ASCII: o
        /// DatabaseInitializer refaz a normalização do que tiver letras acentuadas maiúsculas.
        /// </remarks>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Folders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false, collation: "NOCASE"),
                    ParentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Path = table.Column<string>(type: "TEXT", maxLength: 183, nullable: false, collation: "NOCASE"),
                    Depth = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Folders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false, collation: "NOCASE"),
                    Color = table.Column<string>(type: "TEXT", maxLength: 7, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Folders_ParentId",
                table: "Folders",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Folders_Path",
                table: "Folders",
                column: "Path",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tags_NormalizedName",
                table: "Tags",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FolderId",
                table: "Automations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TagId",
                table: "AutomationTags",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Converte as etiquetas existentes (uuid v4 em maiúsculas, o formato que o EF grava).
            migrationBuilder.Sql("""
                INSERT INTO "Tags" ("Id", "Name", "NormalizedName", "Color", "CreatedAtUtc", "Version")
                SELECT upper(hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-'
                         || substr('89AB', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))),
                       (SELECT t."Value" FROM "AutomationTags" t WHERE lower(trim(t."Value")) = g."Normalized"
                        GROUP BY t."Value" COLLATE BINARY ORDER BY COUNT(*) DESC, MIN(t.rowid) ASC LIMIT 1),
                       g."Normalized", NULL, strftime('%Y-%m-%d %H:%M:%f', 'now'), 0
                FROM (SELECT DISTINCT lower(trim("Value")) AS "Normalized" FROM "AutomationTags") g;
                """);

            migrationBuilder.Sql("""
                UPDATE "AutomationTags"
                SET "TagId" = (SELECT g."Id" FROM "Tags" g WHERE g."NormalizedName" = lower(trim("AutomationTags"."Value")));
                """);

            // Grafias equivalentes na mesma automação (ex.: "Kerdos" e "kerdos") viram uma ligação só.
            migrationBuilder.Sql("""
                DELETE FROM "AutomationTags"
                WHERE rowid NOT IN (SELECT MIN(rowid) FROM "AutomationTags" GROUP BY "AutomationId", "TagId");
                """);

            migrationBuilder.DropIndex(
                name: "IX_AutomationTags_AutomationId_Value",
                table: "AutomationTags");

            migrationBuilder.DropIndex(
                name: "IX_AutomationTags_Value",
                table: "AutomationTags");

            migrationBuilder.DropColumn(
                name: "Value",
                table: "AutomationTags");

            migrationBuilder.CreateIndex(
                name: "IX_AutomationTags_AutomationId_TagId",
                table: "AutomationTags",
                columns: new[] { "AutomationId", "TagId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AutomationTags_TagId",
                table: "AutomationTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_Automations_FolderId",
                table: "Automations",
                column: "FolderId");

            migrationBuilder.AddForeignKey(
                name: "FK_Automations_Folders_FolderId",
                table: "Automations",
                column: "FolderId",
                principalTable: "Folders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_AutomationTags_Tags_TagId",
                table: "AutomationTags",
                column: "TagId",
                principalTable: "Tags",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        /// <remarks>
        /// Volta o nome exibido da etiqueta para cada ligação; pastas e cores se perdem. A tabela de ligações é refeita em SQL
        /// (copia, recria como era e devolve os dados) porque apagar Tags antes dispararia o ON DELETE CASCADE sobre ela.
        /// </remarks>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE "AutomationTagsBackup" AS
                SELECT a."Id", a."AutomationId", g."Name" AS "Value"
                FROM "AutomationTags" a JOIN "Tags" g ON g."Id" = a."TagId";
                """);

            migrationBuilder.Sql("""DROP TABLE "AutomationTags";""");

            migrationBuilder.Sql("""
                CREATE TABLE "AutomationTags" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_AutomationTags" PRIMARY KEY,
                    "Value" TEXT NOT NULL COLLATE NOCASE,
                    "AutomationId" TEXT NOT NULL,
                    CONSTRAINT "FK_AutomationTags_Automations_AutomationId" FOREIGN KEY ("AutomationId") REFERENCES "Automations" ("Id") ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                INSERT INTO "AutomationTags" ("Id", "Value", "AutomationId")
                SELECT "Id", "Value", "AutomationId" FROM "AutomationTagsBackup";
                """);

            migrationBuilder.Sql("""DROP TABLE "AutomationTagsBackup";""");

            migrationBuilder.Sql("""CREATE UNIQUE INDEX "IX_AutomationTags_AutomationId_Value" ON "AutomationTags" ("AutomationId", "Value");""");
            migrationBuilder.Sql("""CREATE INDEX "IX_AutomationTags_Value" ON "AutomationTags" ("Value");""");

            migrationBuilder.DropForeignKey(
                name: "FK_Automations_Folders_FolderId",
                table: "Automations");

            migrationBuilder.DropIndex(
                name: "IX_Automations_FolderId",
                table: "Automations");

            migrationBuilder.DropColumn(
                name: "FolderId",
                table: "Automations");

            migrationBuilder.DropTable(
                name: "Folders");

            migrationBuilder.DropTable(
                name: "Tags");
        }
    }
}
