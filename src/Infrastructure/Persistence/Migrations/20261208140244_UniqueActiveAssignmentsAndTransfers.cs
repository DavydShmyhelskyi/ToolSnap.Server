using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UniqueActiveAssignmentsAndTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments");

            migrationBuilder.CreateIndex(
                name: "ux_tool_transfers_pending",
                table: "tool_transfers",
                column: "tool_assignment_id",
                unique: true,
                filter: "status = 0");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments",
                column: "tool_id",
                unique: true,
                filter: "returned_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_tool_transfers_pending",
                table: "tool_transfers");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments",
                column: "tool_id",
                filter: "returned_at IS NULL");
        }
    }
}
