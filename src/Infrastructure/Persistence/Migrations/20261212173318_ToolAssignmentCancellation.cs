using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ToolAssignmentCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities");

            migrationBuilder.AddColumn<string>(
                name: "cancel_reason",
                table: "tool_assignments",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "cancelled_at",
                table: "tool_assignments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cancelled_by_user_id",
                table: "tool_assignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities",
                column: "tool_assignment_id",
                unique: true,
                filter: "closed_at IS NULL AND status = 0");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_cancelled_by_user_id",
                table: "tool_assignments",
                column: "cancelled_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_tool_assignments_users_cancelled_by_user_id",
                table: "tool_assignments",
                column: "cancelled_by_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_tool_assignments_users_cancelled_by_user_id",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_cancelled_by_user_id",
                table: "tool_assignments");

            migrationBuilder.DropColumn(
                name: "cancel_reason",
                table: "tool_assignments");

            migrationBuilder.DropColumn(
                name: "cancelled_at",
                table: "tool_assignments");

            migrationBuilder.DropColumn(
                name: "cancelled_by_user_id",
                table: "tool_assignments");

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities",
                column: "tool_assignment_id",
                unique: true,
                filter: "closed_at IS NULL");
        }
    }
}
