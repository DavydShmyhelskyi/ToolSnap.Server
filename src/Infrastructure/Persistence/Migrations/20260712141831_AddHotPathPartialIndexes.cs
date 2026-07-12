using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHotPathPartialIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities",
                column: "tool_assignment_id",
                filter: "closed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_user_id_open",
                table: "tool_liabilities",
                column: "user_id",
                filter: "closed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_due_reminder_pending",
                table: "tool_assignments",
                column: "due_at",
                filter: "returned_at IS NULL AND reminder_sent_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments",
                column: "tool_id",
                filter: "returned_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_user_id_active",
                table: "tool_assignments",
                column: "user_id",
                filter: "returned_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities");

            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_user_id_open",
                table: "tool_liabilities");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_due_reminder_pending",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_user_id_active",
                table: "tool_assignments");
        }
    }
}
