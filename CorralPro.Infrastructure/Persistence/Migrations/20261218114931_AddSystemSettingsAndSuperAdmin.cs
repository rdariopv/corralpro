using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CorralPro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemSettingsAndSuperAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "system_settings",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    value = table.Column<string>(type: "text", nullable: false),
                    value_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "STRING"),
                    description = table.Column<string>(type: "text", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_system_settings", x => x.key);
                });

            migrationBuilder.Sql("""
                INSERT INTO system_settings (key, value, value_type, description, updated_at, updated_by)
                VALUES
                    ('SUPPORT_WHATSAPP_PHONE', '59169663125', 'STRING', 'Número de WhatsApp de soporte para activación y cobranza (solo dígitos con código de país).', now(), 'MigrationSeed'),
                    ('SUPPORT_WHATSAPP_TEMPLATE', 'Hola soporte CorralPro, deseo activar la licencia de mi finca: {farmName} (ID: {farmId}). País: {countryCode}.', 'STRING', 'Plantilla de mensaje WhatsApp con variables {farmName}, {farmId} y {countryCode}.', now(), 'MigrationSeed'),
                    ('DEFAULT_TRIAL_DAYS', '7', 'INT', 'Días de prueba silenciosa asignados automáticamente a cada nueva finca registrada.', now(), 'MigrationSeed'),
                    ('EXPIRING_WARNING_DAYS', '5', 'INT', 'Ventana en días previos al vencimiento para clasificar una finca como ''Por vencer''.', now(), 'MigrationSeed'),
                    ('DEFAULT_PLAN_PRICE_BOB', '100', 'DECIMAL', 'Precio mensual sugerido del plan PRO en Bolivianos (BOB).', now(), 'MigrationSeed'),
                    ('DEFAULT_ALLOWED_RADIUS_METERS', '150', 'INT', 'Radio de geocerca por defecto (en metros) cuando una finca nueva no especifica otro.', now(), 'MigrationSeed'),
                    ('LOCK_CHECK_ENABLED', 'true', 'BOOL', 'Habilita o deshabilita el bloqueo automático HTTP 402 en escrituras cuando vence una licencia.', now(), 'MigrationSeed')
                ON CONFLICT (key) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "system_settings");
        }
    }
}
