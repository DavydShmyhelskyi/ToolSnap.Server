using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AiCallLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_calls",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_calls", x => x.id);
                    table.ForeignKey(
                        name: "fk_ai_calls_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_calls_company_id",
                table: "ai_calls",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_calls_company_id_created_at",
                table: "ai_calls",
                columns: new[] { "company_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_ai_calls_subject_id",
                table: "ai_calls",
                column: "subject_id");

            // Виклики останньої доби, щоб після оновлення серед дня ліміт не почався спочатку.
            migrationBuilder.Sql("""
                INSERT INTO ai_calls (id, company_id, subject_id, created_at)
                SELECT gen_random_uuid(), company_id, id, created_at FROM detection_jobs
                WHERE created_at > now() - interval '1 day' AND NOT (status = 'cancelled' AND attempts = 0)
                UNION ALL
                SELECT gen_random_uuid(), company_id, report_id, created_at FROM photo_comparisons
                WHERE created_at > now() - interval '1 day'
                UNION ALL
                SELECT gen_random_uuid(), company_id, id, compared_at FROM photo_checks
                WHERE compared_at > now() - interval '1 day';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_calls");
        }
    }
}
