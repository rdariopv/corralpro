using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CorralPro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFarmPolygonGeojson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "polygon_geojson",
                table: "farms",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "polygon_geojson",
                table: "farms");
        }
    }
}
