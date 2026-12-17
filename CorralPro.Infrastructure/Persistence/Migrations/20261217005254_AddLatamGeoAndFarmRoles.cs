using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CorralPro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLatamGeoAndFarmRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "timezone",
                table: "farms",
                newName: "time_zone");

            migrationBuilder.AddColumn<Guid>(
                name: "farm_role_id",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_outside_farm",
                table: "paddock_movements",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_outside_farm",
                table: "milking_records",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "time_zone",
                table: "farms",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "America/La_Paz",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AddColumn<int>(
                name: "allowed_radius_meters",
                table: "farms",
                type: "integer",
                nullable: false,
                defaultValue: 500);

            migrationBuilder.AddColumn<decimal>(
                name: "corral_lat",
                table: "farms",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "corral_lng",
                table: "farms",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "country_code",
                table: "farms",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "BO");

            migrationBuilder.AddColumn<string>(
                name: "phone",
                table: "farms",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_outside_farm",
                table: "farm_events",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_outside_farm",
                table: "farm_audits",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "farm_roles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    permissions_json = table.Column<string>(type: "jsonb", nullable: false),
                    is_system_default = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_farm_roles", x => x.id);
                    table.ForeignKey(
                        name: "FK_farm_roles_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_users_farm_id_farm_role_id",
                table: "users",
                columns: new[] { "farm_id", "farm_role_id" });

            migrationBuilder.CreateIndex(
                name: "IX_users_farm_role_id",
                table: "users",
                column: "farm_role_id");

            migrationBuilder.CreateIndex(
                name: "IX_farm_roles_farm_id_code",
                table: "farm_roles",
                columns: new[] { "farm_id", "code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_users_farm_roles_farm_role_id",
                table: "users",
                column: "farm_role_id",
                principalTable: "farm_roles",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql("""
                ALTER TABLE farm_roles ENABLE ROW LEVEL SECURITY;
                ALTER TABLE farm_roles FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS farm_isolation ON farm_roles;
                CREATE POLICY farm_isolation ON farm_roles
                    USING (farm_id = current_farm_id())
                    WITH CHECK (farm_id = current_farm_id());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS farm_isolation ON farm_roles;
                ALTER TABLE farm_roles DISABLE ROW LEVEL SECURITY;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_users_farm_roles_farm_role_id",
                table: "users");

            migrationBuilder.DropTable(
                name: "farm_roles");

            migrationBuilder.DropIndex(
                name: "IX_users_farm_id_farm_role_id",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_farm_role_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "farm_role_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "is_outside_farm",
                table: "paddock_movements");

            migrationBuilder.DropColumn(
                name: "is_outside_farm",
                table: "milking_records");

            migrationBuilder.DropColumn(
                name: "allowed_radius_meters",
                table: "farms");

            migrationBuilder.DropColumn(
                name: "corral_lat",
                table: "farms");

            migrationBuilder.DropColumn(
                name: "corral_lng",
                table: "farms");

            migrationBuilder.DropColumn(
                name: "country_code",
                table: "farms");

            migrationBuilder.DropColumn(
                name: "phone",
                table: "farms");

            migrationBuilder.DropColumn(
                name: "is_outside_farm",
                table: "farm_events");

            migrationBuilder.DropColumn(
                name: "is_outside_farm",
                table: "farm_audits");

            migrationBuilder.RenameColumn(
                name: "time_zone",
                table: "farms",
                newName: "timezone");

            migrationBuilder.AlterColumn<string>(
                name: "timezone",
                table: "farms",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldDefaultValue: "America/La_Paz");
        }
    }
}
