using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ToolNicknames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "nickname",
                table: "tools",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "nickname_in_gemini",
                table: "tools",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "nickname_note",
                table: "tools",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "chosen_nickname",
                table: "action_evidence",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_tools_company_id_nickname",
                table: "tools",
                columns: new[] { "company_id", "nickname" },
                unique: true,
                filter: "nickname IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tools_company_id_nickname",
                table: "tools");

            migrationBuilder.DropColumn(
                name: "nickname",
                table: "tools");

            migrationBuilder.DropColumn(
                name: "nickname_in_gemini",
                table: "tools");

            migrationBuilder.DropColumn(
                name: "nickname_note",
                table: "tools");

            migrationBuilder.DropColumn(
                name: "chosen_nickname",
                table: "action_evidence");
        }
    }
}
