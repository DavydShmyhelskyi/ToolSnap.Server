using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceSingleOpenLiability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities");

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities",
                column: "tool_assignment_id",
                unique: true,
                filter: "closed_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities");

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_assignment_open",
                table: "tool_liabilities",
                column: "tool_assignment_id",
                filter: "closed_at IS NULL");
        }
    }
}
