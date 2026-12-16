using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CorralPro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBatchAnimalAndFarmEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "batch_code",
                table: "animals",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "birth_count",
                table: "animals",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "animals",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "last_birth_date",
                table: "animals",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "productive_status",
                table: "animals",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "MILKING");

            migrationBuilder.CreateTable(
                name: "farm_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    worker_id = table.Column<Guid>(type: "uuid", nullable: false),
                    animal_id = table.Column<Guid>(type: "uuid", nullable: true),
                    paddock_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    calf_gender = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    calf_tag_number = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    photo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    recorded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    gps_lat = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    gps_lng = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_farm_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_farm_events_animals_animal_id",
                        column: x => x.animal_id,
                        principalTable: "animals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_farm_events_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_farm_events_paddocks_paddock_id",
                        column: x => x.paddock_id,
                        principalTable: "paddocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_farm_events_users_worker_id",
                        column: x => x.worker_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_animals_farm_id_batch_code",
                table: "animals",
                columns: new[] { "farm_id", "batch_code" },
                filter: "batch_code IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_farm_events_animal_id",
                table: "farm_events",
                column: "animal_id");

            migrationBuilder.CreateIndex(
                name: "IX_farm_events_farm_id_animal_id",
                table: "farm_events",
                columns: new[] { "farm_id", "animal_id" });

            migrationBuilder.CreateIndex(
                name: "IX_farm_events_farm_id_event_category_recorded_at",
                table: "farm_events",
                columns: new[] { "farm_id", "event_category", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "IX_farm_events_farm_id_recorded_at",
                table: "farm_events",
                columns: new[] { "farm_id", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "IX_farm_events_paddock_id",
                table: "farm_events",
                column: "paddock_id");

            migrationBuilder.CreateIndex(
                name: "IX_farm_events_worker_id",
                table: "farm_events",
                column: "worker_id");

            migrationBuilder.Sql("""
                ALTER TABLE farm_events ENABLE ROW LEVEL SECURITY;
                ALTER TABLE farm_events FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS farm_isolation ON farm_events;
                CREATE POLICY farm_isolation ON farm_events
                    USING (farm_id = current_farm_id())
                    WITH CHECK (farm_id = current_farm_id());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS farm_isolation ON farm_events;
                ALTER TABLE farm_events DISABLE ROW LEVEL SECURITY;
                """);

            migrationBuilder.DropTable(
                name: "farm_events");

            migrationBuilder.DropIndex(
                name: "IX_animals_farm_id_batch_code",
                table: "animals");

            migrationBuilder.DropColumn(
                name: "batch_code",
                table: "animals");

            migrationBuilder.DropColumn(
                name: "birth_count",
                table: "animals");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "animals");

            migrationBuilder.DropColumn(
                name: "last_birth_date",
                table: "animals");

            migrationBuilder.DropColumn(
                name: "productive_status",
                table: "animals");
        }
    }
}
