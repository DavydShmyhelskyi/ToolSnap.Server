using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PhotoChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "photo_checks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_type = table.Column<string>(type: "varchar(30)", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "varchar(10)", nullable: false),
                    tool_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    photo_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "varchar(12)", nullable: false),
                    wait_reason = table.Column<string>(type: "varchar(12)", nullable: true),
                    next_attempt_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    locked_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    failures = table.Column<int>(type: "integer", nullable: false),
                    finished_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    mismatch = table.Column<bool>(type: "boolean", nullable: false),
                    seen_tool = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    compared_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    photos_hash = table.Column<string>(type: "varchar(64)", nullable: true),
                    comparable = table.Column<bool>(type: "boolean", nullable: true),
                    findings = table.Column<string>(type: "jsonb", nullable: true),
                    damaged = table.Column<bool>(type: "boolean", nullable: false),
                    decision = table.Column<string>(type: "varchar(10)", nullable: true),
                    decided_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    decision_note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_photo_checks", x => x.id);
                    table.ForeignKey(
                        name: "fk_photo_checks_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_photo_checks_company_id",
                table: "photo_checks",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_photo_checks_company_id_compared_at",
                table: "photo_checks",
                columns: new[] { "company_id", "compared_at" });

            migrationBuilder.CreateIndex(
                name: "ix_photo_checks_company_id_photos_hash",
                table: "photo_checks",
                columns: new[] { "company_id", "photos_hash" });

            migrationBuilder.CreateIndex(
                name: "ix_photo_checks_status_next_attempt_at",
                table: "photo_checks",
                columns: new[] { "status", "next_attempt_at" });

            migrationBuilder.CreateIndex(
                name: "ix_photo_checks_subject_type_subject_id_action",
                table: "photo_checks",
                columns: new[] { "subject_type", "subject_id", "action" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "photo_checks");
        }
    }
}
