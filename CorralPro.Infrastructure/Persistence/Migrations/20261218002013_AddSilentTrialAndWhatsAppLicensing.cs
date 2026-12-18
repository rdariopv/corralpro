using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CorralPro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSilentTrialAndWhatsAppLicensing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "payment_method",
                table: "subscription_payments",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<string>(
                name: "approved_by",
                table: "subscription_payments",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "subscription_payments",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "period_end",
                table: "subscription_payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "period_start",
                table: "subscription_payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "plan_status",
                table: "farms",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "TRIAL");

            migrationBuilder.AddColumn<string>(
                name: "plan_type",
                table: "farms",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "FREE");

            migrationBuilder.AddColumn<DateTime>(
                name: "subscription_end_date",
                table: "farms",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "approved_by",
                table: "subscription_payments");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "subscription_payments");

            migrationBuilder.DropColumn(
                name: "period_end",
                table: "subscription_payments");

            migrationBuilder.DropColumn(
                name: "period_start",
                table: "subscription_payments");

            migrationBuilder.DropColumn(
                name: "plan_status",
                table: "farms");

            migrationBuilder.DropColumn(
                name: "plan_type",
                table: "farms");

            migrationBuilder.DropColumn(
                name: "subscription_end_date",
                table: "farms");

            migrationBuilder.AlterColumn<string>(
                name: "payment_method",
                table: "subscription_payments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);
        }
    }
}
