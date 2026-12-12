using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "work_shifts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    start_latitude = table.Column<double>(type: "double precision", nullable: true),
                    start_longitude = table.Column<double>(type: "double precision", nullable: true),
                    end_latitude = table.Column<double>(type: "double precision", nullable: true),
                    end_longitude = table.Column<double>(type: "double precision", nullable: true),
                    source = table.Column<string>(type: "varchar(10)", nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_shifts", x => x.id);
                    table.CheckConstraint("ck_work_shifts_ended_after_started", "ended_at IS NULL OR ended_at > started_at");
                    table.ForeignKey(
                        name: "fk_work_shifts_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_shifts_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_breaks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_breaks", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_breaks_work_shifts_shift_id",
                        column: x => x.shift_id,
                        principalTable: "work_shifts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_shift_edits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                    edited_by = table.Column<Guid>(type: "uuid", nullable: false),
                    edited_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    old_started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    old_ended_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    new_started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    new_ended_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_shift_edits", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_shift_edits_users_edited_by",
                        column: x => x.edited_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_shift_edits_work_shifts_shift_id",
                        column: x => x.shift_id,
                        principalTable: "work_shifts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_breaks_shift_id_open",
                table: "work_breaks",
                column: "shift_id",
                unique: true,
                filter: "ended_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_work_shift_edits_edited_by",
                table: "work_shift_edits",
                column: "edited_by");

            migrationBuilder.CreateIndex(
                name: "ix_work_shift_edits_shift_id",
                table: "work_shift_edits",
                column: "shift_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_shifts_location_id",
                table: "work_shifts",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_shifts_started_at",
                table: "work_shifts",
                column: "started_at");

            migrationBuilder.CreateIndex(
                name: "ix_work_shifts_user_id_open",
                table: "work_shifts",
                column: "user_id",
                unique: true,
                filter: "ended_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_work_shifts_user_id_started_at",
                table: "work_shifts",
                columns: new[] { "user_id", "started_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_breaks");

            migrationBuilder.DropTable(
                name: "work_shift_edits");

            migrationBuilder.DropTable(
                name: "work_shifts");
        }
    }
}
