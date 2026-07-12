using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBrandToModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "brand_id",
                table: "models",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_models_brand_id",
                table: "models",
                column: "brand_id");

            migrationBuilder.AddForeignKey(
                name: "fk_models_brands_brand_id",
                table: "models",
                column: "brand_id",
                principalTable: "brands",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_models_brands_brand_id",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_models_brand_id",
                table: "models");

            migrationBuilder.DropColumn(
                name: "brand_id",
                table: "models");
        }
    }
}
