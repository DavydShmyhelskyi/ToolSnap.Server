using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ListOrderIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_taken_at",
                table: "tool_assignments",
                column: "taken_at");

            migrationBuilder.CreateIndex(
                name: "ix_photo_sessions_company_id_created_at",
                table: "photo_sessions",
                columns: new[] { "company_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_taken_at",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_photo_sessions_company_id_created_at",
                table: "photo_sessions");
        }
    }
}
