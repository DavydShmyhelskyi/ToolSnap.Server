using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddToolLiabilityClaims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tool_liability_claims",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tool_liability_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "varchar(1000)", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    submitted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    resolved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    resolution_note = table.Column<string>(type: "varchar(1000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tool_liability_claims", x => x.id);
                    table.ForeignKey(
                        name: "fk_tool_liability_claims_files_receipt_file_id",
                        column: x => x.receipt_file_id,
                        principalTable: "files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tool_liability_claims_tool_liabilities_tool_liability_id",
                        column: x => x.tool_liability_id,
                        principalTable: "tool_liabilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tool_liability_claims_pending",
                table: "tool_liability_claims",
                column: "tool_liability_id",
                unique: true,
                filter: "status = 0");

            migrationBuilder.CreateIndex(
                name: "ix_tool_liability_claims_receipt_file_id",
                table: "tool_liability_claims",
                column: "receipt_file_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_liability_claims_tool_liability_id",
                table: "tool_liability_claims",
                column: "tool_liability_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tool_liability_claims");
        }
    }
}
