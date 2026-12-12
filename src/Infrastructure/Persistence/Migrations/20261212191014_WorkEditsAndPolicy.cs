using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkEditsAndPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "edited_at",
                table: "work_shifts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "new_worked_minutes",
                table: "work_shift_edits",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "old_worked_minutes",
                table: "work_shift_edits",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "edited_at",
                table: "work_reports",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "removed_at",
                table: "work_report_photos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "company_edit_policies",
                columns: table => new
                {
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    max_days = table.Column<int>(type: "integer", nullable: false),
                    close_working_day = table.Column<int>(type: "integer", nullable: false),
                    close_hour = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_company_edit_policies", x => x.company_id);
                });

            migrationBuilder.CreateTable(
                name: "work_report_edits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    edited_by = table.Column<Guid>(type: "uuid", nullable: false),
                    edited_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    old_note = table.Column<string>(type: "text", nullable: true),
                    new_note = table.Column<string>(type: "text", nullable: true),
                    photos_added = table.Column<int>(type: "integer", nullable: false),
                    photos_removed = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_report_edits", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_report_edits_report_id",
                table: "work_report_edits",
                column: "report_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "company_edit_policies");

            migrationBuilder.DropTable(
                name: "work_report_edits");

            migrationBuilder.DropColumn(
                name: "edited_at",
                table: "work_shifts");

            migrationBuilder.DropColumn(
                name: "new_worked_minutes",
                table: "work_shift_edits");

            migrationBuilder.DropColumn(
                name: "old_worked_minutes",
                table: "work_shift_edits");

            migrationBuilder.DropColumn(
                name: "edited_at",
                table: "work_reports");

            migrationBuilder.DropColumn(
                name: "removed_at",
                table: "work_report_photos");
        }
    }
}
