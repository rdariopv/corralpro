using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CorralPro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnimalTypesCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "animal_type_id",
                table: "animals",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "animal_types",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    default_stage = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    default_sex = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: true),
                    is_system_default = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_animal_types", x => x.id);
                    table.ForeignKey(
                        name: "FK_animal_types_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_animals_animal_type_id",
                table: "animals",
                column: "animal_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_animal_types_farm_id_code",
                table: "animal_types",
                columns: new[] { "farm_id", "code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_animals_animal_types_animal_type_id",
                table: "animals",
                column: "animal_type_id",
                principalTable: "animal_types",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql("""
                ALTER TABLE animal_types ENABLE ROW LEVEL SECURITY;
                ALTER TABLE animal_types FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS farm_isolation ON animal_types;
                CREATE POLICY farm_isolation ON animal_types
                    USING (farm_id = current_farm_id())
                    WITH CHECK (farm_id = current_farm_id());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS farm_isolation ON animal_types;
                ALTER TABLE animal_types DISABLE ROW LEVEL SECURITY;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_animals_animal_types_animal_type_id",
                table: "animals");

            migrationBuilder.DropTable(
                name: "animal_types");

            migrationBuilder.DropIndex(
                name: "IX_animals_animal_type_id",
                table: "animals");

            migrationBuilder.DropColumn(
                name: "animal_type_id",
                table: "animals");
        }
    }
}
