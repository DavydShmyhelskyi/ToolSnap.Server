using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ActionEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "photos_for_detection",
                type: "varchar(20)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "used_at",
                table: "photo_sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                table: "photo_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_verification",
                table: "detection_jobs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "action_evidence",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_type = table.Column<string>(type: "varchar(30)", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "varchar(10)", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    photo_session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    client_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    received_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    latitude = table.Column<double>(type: "double precision", nullable: true),
                    longitude = table.Column<double>(type: "double precision", nullable: true),
                    distance_meters = table.Column<double>(type: "double precision", nullable: true),
                    usage_value = table.Column<decimal>(type: "numeric(12,1)", precision: 12, scale: 1, nullable: true),
                    chosen_model_id = table.Column<Guid>(type: "uuid", nullable: true),
                    detected_tool_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_action_evidence", x => x.id);
                    table.ForeignKey(
                        name: "fk_action_evidence_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attention_flags",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_type = table.Column<string>(type: "varchar(30)", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "varchar(10)", nullable: false),
                    code = table.Column<string>(type: "varchar(30)", nullable: false),
                    severity = table.Column<string>(type: "varchar(10)", nullable: false),
                    details = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reviewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    review_comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attention_flags", x => x.id);
                    table.ForeignKey(
                        name: "fk_attention_flags_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_action_evidence_company_id",
                table: "action_evidence",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_action_evidence_subject_type_subject_id",
                table: "action_evidence",
                columns: new[] { "subject_type", "subject_id" });

            migrationBuilder.CreateIndex(
                name: "ix_attention_flags_company_id",
                table: "attention_flags",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_attention_flags_company_id_reviewed_at",
                table: "attention_flags",
                columns: new[] { "company_id", "reviewed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_attention_flags_subject_type_subject_id",
                table: "attention_flags",
                columns: new[] { "subject_type", "subject_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "action_evidence");

            migrationBuilder.DropTable(
                name: "attention_flags");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "photos_for_detection");

            migrationBuilder.DropColumn(
                name: "used_at",
                table: "photo_sessions");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "photo_sessions");

            migrationBuilder.DropColumn(
                name: "is_verification",
                table: "detection_jobs");
        }
    }
}
