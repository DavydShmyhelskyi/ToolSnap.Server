using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "work_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift_id = table.Column<Guid>(type: "uuid", nullable: true),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    latitude = table.Column<double>(type: "double precision", nullable: true),
                    longitude = table.Column<double>(type: "double precision", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", nullable: false),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_reports_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_reports_users_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_reports_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_reports_work_shifts_shift_id",
                        column: x => x.shift_id,
                        principalTable: "work_shifts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "work_report_comments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_report_comments", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_report_comments_users_author_id",
                        column: x => x.author_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_report_comments_work_reports_report_id",
                        column: x => x.report_id,
                        principalTable: "work_reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_report_photos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_report_photos", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_report_photos_files_file_id",
                        column: x => x.file_id,
                        principalTable: "files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_report_photos_work_reports_report_id",
                        column: x => x.report_id,
                        principalTable: "work_reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_report_tools",
                columns: table => new
                {
                    report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tool_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_report_tools", x => new { x.report_id, x.tool_id });
                    table.ForeignKey(
                        name: "fk_work_report_tools_tools_tool_id",
                        column: x => x.tool_id,
                        principalTable: "tools",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_report_tools_work_reports_report_id",
                        column: x => x.report_id,
                        principalTable: "work_reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_report_comments_author_id",
                table: "work_report_comments",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_report_comments_report_id",
                table: "work_report_comments",
                column: "report_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_report_photos_file_id",
                table: "work_report_photos",
                column: "file_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_work_report_photos_report_id",
                table: "work_report_photos",
                column: "report_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_report_tools_tool_id",
                table: "work_report_tools",
                column: "tool_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_reports_location_id_occurred_at",
                table: "work_reports",
                columns: new[] { "location_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_work_reports_reviewed_by",
                table: "work_reports",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "ix_work_reports_shift_id",
                table: "work_reports",
                column: "shift_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_reports_status",
                table: "work_reports",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_work_reports_user_id_occurred_at",
                table: "work_reports",
                columns: new[] { "user_id", "occurred_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_report_comments");

            migrationBuilder.DropTable(
                name: "work_report_photos");

            migrationBuilder.DropTable(
                name: "work_report_tools");

            migrationBuilder.DropTable(
                name: "work_reports");
        }
    }
}
