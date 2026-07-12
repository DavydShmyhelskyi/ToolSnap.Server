using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropDetectedToolAssignmentShadowFk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_detected_tools_tool_assignments_tool_assignment_id",
                table: "detected_tools");

            migrationBuilder.DropIndex(
                name: "ix_detected_tools_tool_assignment_id",
                table: "detected_tools");

            migrationBuilder.DropColumn(
                name: "tool_assignment_id",
                table: "detected_tools");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tool_assignment_id",
                table: "detected_tools",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_detected_tools_tool_assignment_id",
                table: "detected_tools",
                column: "tool_assignment_id");

            migrationBuilder.AddForeignKey(
                name: "fk_detected_tools_tool_assignments_tool_assignment_id",
                table: "detected_tools",
                column: "tool_assignment_id",
                principalTable: "tool_assignments",
                principalColumn: "id");
        }
    }
}
