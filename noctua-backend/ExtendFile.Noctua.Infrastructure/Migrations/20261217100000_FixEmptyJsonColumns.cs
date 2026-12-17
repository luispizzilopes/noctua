using ExtendFile.Noctua.Infrastructure.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExtendFile.Noctua.Infrastructure.Migrations
{
    /// <summary>
    /// As migrações AddNotifications e AddResultDelivery criaram colunas JSON com padrão "" (texto vazio, que não é JSON),
    /// e quem já tinha automações ou execuções passou a falhar ao lê-las. Esta migração conserta as linhas existentes.
    /// Não altera o modelo, por isso o snapshot não muda.
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261217100000_FixEmptyJsonColumns")]
    public partial class FixEmptyJsonColumns : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"Automations\" SET \"NotificationPreferences\" = '{}' WHERE \"NotificationPreferences\" = '';");
            migrationBuilder.Sql("UPDATE \"Runs\" SET \"DeliveryWarnings\" = '[]' WHERE \"DeliveryWarnings\" = '';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nada a desfazer: "{}" e "[]" são os valores corretos.
        }
    }
}
