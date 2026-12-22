using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ShowcaseCompany : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "showcase_for_company_id",
                table: "companies",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_companies_showcase_for_company_id",
                table: "companies",
                column: "showcase_for_company_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_companies_companies_showcase_for_company_id",
                table: "companies",
                column: "showcase_for_company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_companies_companies_showcase_for_company_id",
                table: "companies");

            migrationBuilder.DropIndex(
                name: "ix_companies_showcase_for_company_id",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "showcase_for_company_id",
                table: "companies");
        }
    }
}
