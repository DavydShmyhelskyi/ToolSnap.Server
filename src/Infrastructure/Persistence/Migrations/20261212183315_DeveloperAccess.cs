using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DeveloperAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "developer_audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    grant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    developer_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    method = table.Column<string>(type: "varchar(10)", nullable: false),
                    path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_developer_audit", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "developer_grants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code_id = table.Column<string>(type: "varchar(12)", nullable: false),
                    code_hash = table.Column<string>(type: "varchar(64)", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    permissions = table.Column<string>(type: "jsonb", nullable: false),
                    duration_hours = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    developer_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    activated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_developer_grants", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "developer_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "varchar(20)", nullable: false),
                    text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_developer_requests", x => x.id);
                    table.ForeignKey(
                        name: "fk_developer_requests_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_developer_requests_files_file_id",
                        column: x => x.file_id,
                        principalTable: "files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_developer_audit_company_id_at",
                table: "developer_audit",
                columns: new[] { "company_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_developer_grants_code_id",
                table: "developer_grants",
                column: "code_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_developer_grants_company_id",
                table: "developer_grants",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_developer_grants_developer_user_id",
                table: "developer_grants",
                column: "developer_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_developer_requests_company_id",
                table: "developer_requests",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_developer_requests_file_id",
                table: "developer_requests",
                column: "file_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "developer_audit");

            migrationBuilder.DropTable(
                name: "developer_grants");

            migrationBuilder.DropTable(
                name: "developer_requests");
        }
    }
}
