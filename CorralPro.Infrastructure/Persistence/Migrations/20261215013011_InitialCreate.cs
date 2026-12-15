using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CorralPro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "farms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    nickname = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    logo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    owner_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    default_cost_center_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    timezone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    trial_ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    subscription_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    subscription_expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_farms", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "integration_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    event_version = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    cost_center_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    aggregate_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    aggregate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_integration_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_integration_events_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "paddocks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    area_hectares = table.Column<decimal>(type: "numeric(8,3)", precision: 8, scale: 3, nullable: false),
                    forage_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    target_rest_days = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cost_center_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    polygon_geojson = table.Column<string>(type: "jsonb", nullable: true),
                    last_entry_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_exit_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_paddocks", x => x.id);
                    table.ForeignKey(
                        name: "FK_paddocks_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "subscription_payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    payment_method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reference_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    qr_payload = table.Column<string>(type: "text", nullable: false),
                    receipt_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    paid_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    verified_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscription_payments", x => x.id);
                    table.ForeignKey(
                        name: "FK_subscription_payments_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    full_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    email = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    password_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                    table.ForeignKey(
                        name: "FK_users_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "animals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    current_paddock_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ear_tag = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    breed = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    sex = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false),
                    birth_date = table.Column<DateOnly>(type: "date", nullable: true),
                    weight_kg = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    stage = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cost_center_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    photo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_animals", x => x.id);
                    table.ForeignKey(
                        name: "FK_animals_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_animals_paddocks_current_paddock_id",
                        column: x => x.current_paddock_id,
                        principalTable: "paddocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "farm_audits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    auditor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paddock_id = table.Column<Guid>(type: "uuid", nullable: true),
                    audit_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    score_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    findings_summary = table.Column<string>(type: "text", nullable: true),
                    checklist_json = table.Column<string>(type: "jsonb", nullable: false),
                    photo_urls_json = table.Column<string>(type: "jsonb", nullable: false),
                    latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    audited_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_farm_audits", x => x.id);
                    table.ForeignKey(
                        name: "FK_farm_audits_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_farm_audits_paddocks_paddock_id",
                        column: x => x.paddock_id,
                        principalTable: "paddocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_farm_audits_users_auditor_user_id",
                        column: x => x.auditor_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "animal_kardex_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    animal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    quantity_value = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    cost_amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    photo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_animal_kardex_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_animal_kardex_events_animals_animal_id",
                        column: x => x.animal_id,
                        principalTable: "animals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_animal_kardex_events_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_animal_kardex_events_users_recorded_by_user_id",
                        column: x => x.recorded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "feeding_rations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    animal_id = table.Column<Guid>(type: "uuid", nullable: true),
                    paddock_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cost_center_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    feed_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    quantity_kg = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_cost = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    given_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_feeding_rations", x => x.id);
                    table.ForeignKey(
                        name: "FK_feeding_rations_animals_animal_id",
                        column: x => x.animal_id,
                        principalTable: "animals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_feeding_rations_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_feeding_rations_paddocks_paddock_id",
                        column: x => x.paddock_id,
                        principalTable: "paddocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_feeding_rations_users_recorded_by_user_id",
                        column: x => x.recorded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "milking_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    animal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_shift = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    milked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    liters = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    capture_method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    voice_transcript = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    ocr_raw_text = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    photo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    fat_percent = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    protein_percent = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    is_adjusted = table.Column<bool>(type: "boolean", nullable: false),
                    adjustment_reason = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_milking_records", x => x.id);
                    table.ForeignKey(
                        name: "FK_milking_records_animals_animal_id",
                        column: x => x.animal_id,
                        principalTable: "animals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_milking_records_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_milking_records_users_recorded_by_user_id",
                        column: x => x.recorded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "paddock_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    farm_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paddock_id = table.Column<Guid>(type: "uuid", nullable: false),
                    animal_id = table.Column<Guid>(type: "uuid", nullable: true),
                    moved_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    movement_type = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    head_count = table.Column<int>(type: "integer", nullable: false),
                    rest_days_achieved = table.Column<int>(type: "integer", nullable: true),
                    forage_kg_sqm = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: true),
                    latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    moved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_paddock_movements", x => x.id);
                    table.ForeignKey(
                        name: "FK_paddock_movements_animals_animal_id",
                        column: x => x.animal_id,
                        principalTable: "animals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_paddock_movements_farms_farm_id",
                        column: x => x.farm_id,
                        principalTable: "farms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_paddock_movements_paddocks_paddock_id",
                        column: x => x.paddock_id,
                        principalTable: "paddocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_paddock_movements_users_moved_by_user_id",
                        column: x => x.moved_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_animal_kardex_events_animal_id",
                table: "animal_kardex_events",
                column: "animal_id");

            migrationBuilder.CreateIndex(
                name: "IX_animal_kardex_events_farm_id_animal_id_occurred_at",
                table: "animal_kardex_events",
                columns: new[] { "farm_id", "animal_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_animal_kardex_events_farm_id_event_type",
                table: "animal_kardex_events",
                columns: new[] { "farm_id", "event_type" });

            migrationBuilder.CreateIndex(
                name: "IX_animal_kardex_events_recorded_by_user_id",
                table: "animal_kardex_events",
                column: "recorded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_animals_current_paddock_id",
                table: "animals",
                column: "current_paddock_id");

            migrationBuilder.CreateIndex(
                name: "IX_animals_farm_id_current_paddock_id",
                table: "animals",
                columns: new[] { "farm_id", "current_paddock_id" });

            migrationBuilder.CreateIndex(
                name: "IX_animals_farm_id_ear_tag",
                table: "animals",
                columns: new[] { "farm_id", "ear_tag" },
                unique: true,
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_animals_farm_id_updated_at",
                table: "animals",
                columns: new[] { "farm_id", "updated_at" });

            migrationBuilder.CreateIndex(
                name: "IX_farm_audits_auditor_user_id",
                table: "farm_audits",
                column: "auditor_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_farm_audits_farm_id_audited_at",
                table: "farm_audits",
                columns: new[] { "farm_id", "audited_at" });

            migrationBuilder.CreateIndex(
                name: "IX_farm_audits_farm_id_status",
                table: "farm_audits",
                columns: new[] { "farm_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_farm_audits_paddock_id",
                table: "farm_audits",
                column: "paddock_id");

            migrationBuilder.CreateIndex(
                name: "IX_feeding_rations_animal_id",
                table: "feeding_rations",
                column: "animal_id");

            migrationBuilder.CreateIndex(
                name: "IX_feeding_rations_farm_id_animal_id",
                table: "feeding_rations",
                columns: new[] { "farm_id", "animal_id" });

            migrationBuilder.CreateIndex(
                name: "IX_feeding_rations_farm_id_given_at",
                table: "feeding_rations",
                columns: new[] { "farm_id", "given_at" });

            migrationBuilder.CreateIndex(
                name: "IX_feeding_rations_paddock_id",
                table: "feeding_rations",
                column: "paddock_id");

            migrationBuilder.CreateIndex(
                name: "IX_feeding_rations_recorded_by_user_id",
                table: "feeding_rations",
                column: "recorded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_integration_events_farm_id_event_type_occurred_at",
                table: "integration_events",
                columns: new[] { "farm_id", "event_type", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_integration_events_status_occurred_at",
                table: "integration_events",
                columns: new[] { "status", "occurred_at" },
                filter: "status = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_milking_records_animal_id",
                table: "milking_records",
                column: "animal_id");

            migrationBuilder.CreateIndex(
                name: "IX_milking_records_farm_id_animal_id_milked_at",
                table: "milking_records",
                columns: new[] { "farm_id", "animal_id", "milked_at" });

            migrationBuilder.CreateIndex(
                name: "IX_milking_records_farm_id_milked_at",
                table: "milking_records",
                columns: new[] { "farm_id", "milked_at" });

            migrationBuilder.CreateIndex(
                name: "IX_milking_records_recorded_by_user_id",
                table: "milking_records",
                column: "recorded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_paddock_movements_animal_id",
                table: "paddock_movements",
                column: "animal_id");

            migrationBuilder.CreateIndex(
                name: "IX_paddock_movements_farm_id_animal_id_moved_at",
                table: "paddock_movements",
                columns: new[] { "farm_id", "animal_id", "moved_at" });

            migrationBuilder.CreateIndex(
                name: "IX_paddock_movements_farm_id_paddock_id_moved_at",
                table: "paddock_movements",
                columns: new[] { "farm_id", "paddock_id", "moved_at" });

            migrationBuilder.CreateIndex(
                name: "IX_paddock_movements_moved_by_user_id",
                table: "paddock_movements",
                column: "moved_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_paddock_movements_paddock_id",
                table: "paddock_movements",
                column: "paddock_id");

            migrationBuilder.CreateIndex(
                name: "IX_paddocks_farm_id_code",
                table: "paddocks",
                columns: new[] { "farm_id", "code" },
                unique: true,
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_paddocks_farm_id_status",
                table: "paddocks",
                columns: new[] { "farm_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_subscription_payments_farm_id_status_created_at",
                table: "subscription_payments",
                columns: new[] { "farm_id", "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_subscription_payments_reference_code",
                table: "subscription_payments",
                column: "reference_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_farm_id_email",
                table: "users",
                columns: new[] { "farm_id", "email" },
                unique: true,
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_users_farm_id_role",
                table: "users",
                columns: new[] { "farm_id", "role" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "animal_kardex_events");

            migrationBuilder.DropTable(
                name: "farm_audits");

            migrationBuilder.DropTable(
                name: "feeding_rations");

            migrationBuilder.DropTable(
                name: "integration_events");

            migrationBuilder.DropTable(
                name: "milking_records");

            migrationBuilder.DropTable(
                name: "paddock_movements");

            migrationBuilder.DropTable(
                name: "subscription_payments");

            migrationBuilder.DropTable(
                name: "animals");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "paddocks");

            migrationBuilder.DropTable(
                name: "farms");
        }
    }
}
