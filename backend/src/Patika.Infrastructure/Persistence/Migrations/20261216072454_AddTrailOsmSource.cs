using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Patika.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrailOsmSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "osm_id",
                table: "trails",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "osm_stage",
                table: "trails",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_trails_osm_id_osm_stage",
                table: "trails",
                columns: new[] { "osm_id", "osm_stage" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_trails_osm_id_osm_stage",
                table: "trails");

            migrationBuilder.DropColumn(
                name: "osm_id",
                table: "trails");

            migrationBuilder.DropColumn(
                name: "osm_stage",
                table: "trails");
        }
    }
}
