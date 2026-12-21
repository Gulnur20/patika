using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Patika.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPhotoUploader : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                table: "trail_photos",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Şimdiye kadar sadece rotanın sahibi fotoğraf ekleyebiliyordu: eski fotoğrafların ekleyeni o.
            migrationBuilder.Sql(
                "UPDATE trail_photos p SET user_id = t.user_id FROM trails t WHERE t.id = p.trail_id;");

            migrationBuilder.CreateIndex(
                name: "ix_trail_photos_user_id",
                table: "trail_photos",
                column: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_trail_photos_users_user_id",
                table: "trail_photos",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_trail_photos_users_user_id",
                table: "trail_photos");

            migrationBuilder.DropIndex(
                name: "ix_trail_photos_user_id",
                table: "trail_photos");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "trail_photos");
        }
    }
}
