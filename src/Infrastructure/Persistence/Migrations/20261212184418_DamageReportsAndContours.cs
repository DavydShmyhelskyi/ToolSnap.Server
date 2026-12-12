using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DamageReportsAndContours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "contours",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "varchar(10)", nullable: false),
                    title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    side = table.Column<string>(type: "varchar(10)", nullable: false),
                    path = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contours", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "damage_acknowledgements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_damage_acknowledgements", x => x.id);
                    table.ForeignKey(
                        name: "fk_damage_acknowledgements_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "damage_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tool_id = table.Column<Guid>(type: "uuid", nullable: true),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    responsible_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reported_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage = table.Column<string>(type: "varchar(10)", nullable: false),
                    type = table.Column<string>(type: "varchar(20)", nullable: false),
                    severity = table.Column<string>(type: "varchar(10)", nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    place = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    usage = table.Column<decimal>(type: "numeric(12,1)", precision: 12, scale: 1, nullable: true),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reported_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    photo_session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "varchar(10)", nullable: false),
                    repair_cost = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    payer = table.Column<string>(type: "varchar(10)", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    paid_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    decided_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    decided_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decision_note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    maintenance_id = table.Column<Guid>(type: "uuid", nullable: true),
                    liability_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_file_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_damage_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_damage_reports_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_photo_rules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sides = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_photo_rules", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_photo_rules_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contour_choices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tool_type_id = table.Column<Guid>(type: "uuid", nullable: true),
                    side = table.Column<string>(type: "varchar(10)", nullable: false),
                    contour_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contour_choices", x => x.id);
                    table.ForeignKey(
                        name: "fk_contour_choices_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_contour_choices_contours_contour_id",
                        column: x => x.contour_id,
                        principalTable: "contours",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "contours",
                columns: new[] { "id", "created_at", "kind", "path", "side", "title" },
                values: new object[,]
                {
                    { new Guid("c0000000-0000-4000-8000-000000000001"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 22 50 L 22 34 L 30 18 L 70 18 L 78 34 L 78 50 L 22 50 Z M 32 22 L 68 22 L 73 34 L 27 34 Z M 28 40 L 38 40 M 62 40 L 72 40 M 26 50 L 26 56 L 34 56 L 34 50 M 66 50 L 66 56 L 74 56 L 74 50", "front", "Легковик" },
                    { new Guid("c0000000-0000-4000-8000-000000000002"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 22 50 L 22 34 L 30 18 L 70 18 L 78 34 L 78 50 L 22 50 Z M 32 22 L 68 22 L 73 34 L 27 34 Z M 28 40 L 38 40 M 62 40 L 72 40 M 26 50 L 26 56 L 34 56 L 34 50 M 66 50 L 66 56 L 74 56 L 74 50", "back", "Легковик" },
                    { new Guid("c0000000-0000-4000-8000-000000000003"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 46 L 6 34 L 24 30 L 36 16 L 64 16 L 78 30 L 94 34 L 94 46 L 6 46 Z M 18 46 C 18 42.7 20.7 40 24 40 C 27.3 40 30 42.7 30 46 C 30 49.3 27.3 52 24 52 C 20.7 52 18 49.3 18 46 Z M 70 46 C 70 42.7 72.7 40 76 40 C 79.3 40 82 42.7 82 46 C 82 49.3 79.3 52 76 52 C 72.7 52 70 49.3 70 46 Z", "left", "Легковик" },
                    { new Guid("c0000000-0000-4000-8000-000000000004"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 46 L 6 34 L 24 30 L 36 16 L 64 16 L 78 30 L 94 34 L 94 46 L 6 46 Z M 18 46 C 18 42.7 20.7 40 24 40 C 27.3 40 30 42.7 30 46 C 30 49.3 27.3 52 24 52 C 20.7 52 18 49.3 18 46 Z M 70 46 C 70 42.7 72.7 40 76 40 C 79.3 40 82 42.7 82 46 C 82 49.3 79.3 52 76 52 C 72.7 52 70 49.3 70 46 Z", "right", "Легковик" },
                    { new Guid("c0000000-0000-4000-8000-000000000005"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 24 50 L 24 10 L 76 10 L 76 50 Z M 30 16 L 70 16 L 70 30 L 30 30 Z M 30 40 L 40 40 M 60 40 L 70 40 M 28 50 L 28 58 L 36 58 L 36 50 M 64 50 L 64 58 L 72 58 L 72 50", "front", "Вантажівка" },
                    { new Guid("c0000000-0000-4000-8000-000000000006"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 24 50 L 24 10 L 76 10 L 76 50 Z M 30 16 L 70 16 L 70 30 L 30 30 Z M 30 40 L 40 40 M 60 40 L 70 40 M 28 50 L 28 58 L 36 58 L 36 50 M 64 50 L 64 58 L 72 58 L 72 50", "back", "Вантажівка" },
                    { new Guid("c0000000-0000-4000-8000-000000000007"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 4 44 L 4 12 L 62 12 L 62 44 Z M 64 44 L 64 20 L 84 20 L 96 32 L 96 44 Z M 70 24 L 82 24 L 90 32 L 70 32 Z M 12 46 C 12 42.7 14.7 40 18 40 C 21.3 40 24 42.7 24 46 C 24 49.3 21.3 52 18 52 C 14.7 52 12 49.3 12 46 Z M 28 46 C 28 42.7 30.7 40 34 40 C 37.3 40 40 42.7 40 46 C 40 49.3 37.3 52 34 52 C 30.7 52 28 49.3 28 46 Z M 76 46 C 76 42.7 78.7 40 82 40 C 85.3 40 88 42.7 88 46 C 88 49.3 85.3 52 82 52 C 78.7 52 76 49.3 76 46 Z", "left", "Вантажівка" },
                    { new Guid("c0000000-0000-4000-8000-000000000008"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 4 44 L 4 12 L 62 12 L 62 44 Z M 64 44 L 64 20 L 84 20 L 96 32 L 96 44 Z M 70 24 L 82 24 L 90 32 L 70 32 Z M 12 46 C 12 42.7 14.7 40 18 40 C 21.3 40 24 42.7 24 46 C 24 49.3 21.3 52 18 52 C 14.7 52 12 49.3 12 46 Z M 28 46 C 28 42.7 30.7 40 34 40 C 37.3 40 40 42.7 40 46 C 40 49.3 37.3 52 34 52 C 30.7 52 28 49.3 28 46 Z M 76 46 C 76 42.7 78.7 40 82 40 C 85.3 40 88 42.7 88 46 C 88 49.3 85.3 52 82 52 C 78.7 52 76 49.3 76 46 Z", "right", "Вантажівка" },
                    { new Guid("c0000000-0000-4000-8000-000000000009"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 24 50 L 24 16 C 30 10 70 10 76 16 L 76 50 Z M 30 18 L 70 18 L 72 32 L 28 32 Z M 30 40 L 40 40 M 60 40 L 70 40 M 28 50 L 28 57 L 36 57 L 36 50 M 64 50 L 64 57 L 72 57 L 72 50", "front", "Мікроавтобус" },
                    { new Guid("c0000000-0000-4000-8000-000000000010"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 24 50 L 24 16 C 30 10 70 10 76 16 L 76 50 Z M 30 18 L 70 18 L 72 32 L 28 32 Z M 30 40 L 40 40 M 60 40 L 70 40 M 28 50 L 28 57 L 36 57 L 36 50 M 64 50 L 64 57 L 72 57 L 72 50", "back", "Мікроавтобус" },
                    { new Guid("c0000000-0000-4000-8000-000000000011"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 46 L 6 14 L 68 14 L 82 28 L 94 34 L 94 46 Z M 66 18 L 78 28 L 66 28 Z M 40 14 L 40 46 M 18 46 C 18 42.7 20.7 40 24 40 C 27.3 40 30 42.7 30 46 C 30 49.3 27.3 52 24 52 C 20.7 52 18 49.3 18 46 Z M 72 46 C 72 42.7 74.7 40 78 40 C 81.3 40 84 42.7 84 46 C 84 49.3 81.3 52 78 52 C 74.7 52 72 49.3 72 46 Z", "left", "Мікроавтобус" },
                    { new Guid("c0000000-0000-4000-8000-000000000012"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 46 L 6 14 L 68 14 L 82 28 L 94 34 L 94 46 Z M 66 18 L 78 28 L 66 28 Z M 40 14 L 40 46 M 18 46 C 18 42.7 20.7 40 24 40 C 27.3 40 30 42.7 30 46 C 30 49.3 27.3 52 24 52 C 20.7 52 18 49.3 18 46 Z M 72 46 C 72 42.7 74.7 40 78 40 C 81.3 40 84 42.7 84 46 C 84 49.3 81.3 52 78 52 C 74.7 52 72 49.3 72 46 Z", "right", "Мікроавтобус" },
                    { new Guid("c0000000-0000-4000-8000-000000000013"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 16 L 6 6 L 16 6 M 84 6 L 94 6 L 94 16 M 94 44 L 94 54 L 84 54 M 16 54 L 6 54 L 6 44", "front", "Загальна рамка" },
                    { new Guid("c0000000-0000-4000-8000-000000000014"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 16 L 6 6 L 16 6 M 84 6 L 94 6 L 94 16 M 94 44 L 94 54 L 84 54 M 16 54 L 6 54 L 6 44", "back", "Загальна рамка" },
                    { new Guid("c0000000-0000-4000-8000-000000000015"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 16 L 6 6 L 16 6 M 84 6 L 94 6 L 94 16 M 94 44 L 94 54 L 84 54 M 16 54 L 6 54 L 6 44", "left", "Загальна рамка" },
                    { new Guid("c0000000-0000-4000-8000-000000000016"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 16 L 6 6 L 16 6 M 84 6 L 94 6 L 94 16 M 94 44 L 94 54 L 84 54 M 16 54 L 6 54 L 6 44", "right", "Загальна рамка" },
                    { new Guid("c0000000-0000-4000-8000-000000000017"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 14 18 L 58 18 L 66 22 L 80 22 L 80 30 L 66 30 L 58 34 L 40 34 L 36 52 L 20 52 L 26 34 L 14 34 Z M 80 26 L 94 26", "any", "Дриль" },
                    { new Guid("c0000000-0000-4000-8000-000000000018"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 16 20 L 60 20 L 70 24 L 70 30 L 60 34 L 44 34 L 42 46 L 46 56 L 24 56 L 30 46 L 32 34 L 16 34 Z M 70 27 L 90 27", "any", "Шуруповерт" },
                    { new Guid("c0000000-0000-4000-8000-000000000019"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 8 28 C 8 24 12 22 16 22 L 56 22 L 66 16 L 76 16 L 76 36 L 56 36 L 16 34 C 12 34 8 32 8 28 Z M 62 38 C 62 29.2 69.2 22 78 22 C 86.8 22 94 29.2 94 38 C 94 46.8 86.8 54 78 54 C 69.2 54 62 46.8 62 38 Z", "any", "Болгарка" },
                    { new Guid("c0000000-0000-4000-8000-000000000020"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 10 20 L 56 20 L 64 24 L 76 24 L 76 32 L 64 32 L 56 38 L 36 38 L 34 54 L 20 54 L 22 38 L 10 38 Z M 76 28 L 96 28 M 44 38 L 46 46 L 54 46 L 54 38", "any", "Перфоратор" },
                    { new Guid("c0000000-0000-4000-8000-000000000021"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 10 12 L 10 6 L 20 6 M 80 6 L 90 6 L 90 12 M 90 48 L 90 54 L 80 54 M 20 54 L 10 54 L 10 48", "any", "Загальний" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_contour_choices_company_id",
                table: "contour_choices",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_contour_choices_contour_id",
                table: "contour_choices",
                column: "contour_id");

            migrationBuilder.CreateIndex(
                name: "ix_damage_acknowledgements_company_id",
                table: "damage_acknowledgements",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_damage_acknowledgements_report_id_user_id",
                table: "damage_acknowledgements",
                columns: new[] { "report_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_damage_reports_company_id",
                table: "damage_reports",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_damage_reports_company_id_status",
                table: "damage_reports",
                columns: new[] { "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_damage_reports_responsible_user_id",
                table: "damage_reports",
                column: "responsible_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_damage_reports_tool_id",
                table: "damage_reports",
                column: "tool_id");

            migrationBuilder.CreateIndex(
                name: "ix_damage_reports_vehicle_id",
                table: "damage_reports",
                column: "vehicle_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_photo_rules_company_id",
                table: "vehicle_photo_rules",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_photo_rules_company_id_vehicle_category_id",
                table: "vehicle_photo_rules",
                columns: new[] { "company_id", "vehicle_category_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contour_choices");

            migrationBuilder.DropTable(
                name: "damage_acknowledgements");

            migrationBuilder.DropTable(
                name: "damage_reports");

            migrationBuilder.DropTable(
                name: "vehicle_photo_rules");

            migrationBuilder.DropTable(
                name: "contours");
        }
    }
}
