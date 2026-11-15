using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddToolAssignmentDamage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "damage_note",
                table: "tool_assignments",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "damage_photo_file_id",
                table: "tool_assignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_damaged",
                table: "tool_assignments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_damage_photo_file_id",
                table: "tool_assignments",
                column: "damage_photo_file_id");

            migrationBuilder.AddForeignKey(
                name: "fk_tool_assignments_files_damage_photo_file_id",
                table: "tool_assignments",
                column: "damage_photo_file_id",
                principalTable: "files",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_tool_assignments_files_damage_photo_file_id",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_damage_photo_file_id",
                table: "tool_assignments");

            migrationBuilder.DropColumn(
                name: "damage_note",
                table: "tool_assignments");

            migrationBuilder.DropColumn(
                name: "damage_photo_file_id",
                table: "tool_assignments");

            migrationBuilder.DropColumn(
                name: "is_damaged",
                table: "tool_assignments");
        }
    }
}
