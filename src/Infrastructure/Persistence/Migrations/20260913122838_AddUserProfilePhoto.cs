using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserProfilePhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "photo_file_id",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_photo_file_id",
                table: "users",
                column: "photo_file_id");

            migrationBuilder.AddForeignKey(
                name: "fk_users_files_photo_file_id",
                table: "users",
                column: "photo_file_id",
                principalTable: "files",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_users_files_photo_file_id",
                table: "users");

            migrationBuilder.DropIndex(
                name: "ix_users_photo_file_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "photo_file_id",
                table: "users");
        }
    }
}
