using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompanyDictionaries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_vehicle_models_vehicle_brand_id_vehicle_category_id_title",
                table: "vehicle_models");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_document_types_title",
                table: "vehicle_document_types");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_categories_title",
                table: "vehicle_categories");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_brands_title",
                table: "vehicle_brands");

            migrationBuilder.DropIndex(
                name: "ix_tool_types_title",
                table: "tool_types");

            migrationBuilder.DropIndex(
                name: "ix_models_brand_id_tool_type_id_title",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_location_types_title",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_brands_title",
                table: "brands");

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "vehicle_models",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "vehicle_document_types",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "vehicle_categories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "vehicle_brands",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_types",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "models",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "location_types",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "brands",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_models_company_id",
                table: "vehicle_models",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_models_vehicle_brand_id_vehicle_category_id_title_c",
                table: "vehicle_models",
                columns: new[] { "vehicle_brand_id", "vehicle_category_id", "title", "company_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_document_types_company_id",
                table: "vehicle_document_types",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_document_types_title_company_id",
                table: "vehicle_document_types",
                columns: new[] { "title", "company_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_categories_company_id",
                table: "vehicle_categories",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_categories_title_company_id",
                table: "vehicle_categories",
                columns: new[] { "title", "company_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_brands_company_id",
                table: "vehicle_brands",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_brands_title_company_id",
                table: "vehicle_brands",
                columns: new[] { "title", "company_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_tool_types_company_id",
                table: "tool_types",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_types_title_company_id",
                table: "tool_types",
                columns: new[] { "title", "company_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_models_brand_id_tool_type_id_title_company_id",
                table: "models",
                columns: new[] { "brand_id", "tool_type_id", "title", "company_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_models_company_id",
                table: "models",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_location_types_company_id",
                table: "location_types",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_location_types_title_company_id",
                table: "location_types",
                columns: new[] { "title", "company_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_brands_company_id",
                table: "brands",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_brands_title_company_id",
                table: "brands",
                columns: new[] { "title", "company_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddForeignKey(
                name: "fk_brands_companies_company_id",
                table: "brands",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_location_types_companies_company_id",
                table: "location_types",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_models_companies_company_id",
                table: "models",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tool_types_companies_company_id",
                table: "tool_types",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_vehicle_brands_companies_company_id",
                table: "vehicle_brands",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_vehicle_categories_companies_company_id",
                table: "vehicle_categories",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_vehicle_document_types_companies_company_id",
                table: "vehicle_document_types",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_vehicle_models_companies_company_id",
                table: "vehicle_models",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_brands_companies_company_id",
                table: "brands");

            migrationBuilder.DropForeignKey(
                name: "fk_location_types_companies_company_id",
                table: "location_types");

            migrationBuilder.DropForeignKey(
                name: "fk_models_companies_company_id",
                table: "models");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_types_companies_company_id",
                table: "tool_types");

            migrationBuilder.DropForeignKey(
                name: "fk_vehicle_brands_companies_company_id",
                table: "vehicle_brands");

            migrationBuilder.DropForeignKey(
                name: "fk_vehicle_categories_companies_company_id",
                table: "vehicle_categories");

            migrationBuilder.DropForeignKey(
                name: "fk_vehicle_document_types_companies_company_id",
                table: "vehicle_document_types");

            migrationBuilder.DropForeignKey(
                name: "fk_vehicle_models_companies_company_id",
                table: "vehicle_models");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_models_company_id",
                table: "vehicle_models");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_models_vehicle_brand_id_vehicle_category_id_title_c",
                table: "vehicle_models");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_document_types_company_id",
                table: "vehicle_document_types");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_document_types_title_company_id",
                table: "vehicle_document_types");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_categories_company_id",
                table: "vehicle_categories");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_categories_title_company_id",
                table: "vehicle_categories");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_brands_company_id",
                table: "vehicle_brands");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_brands_title_company_id",
                table: "vehicle_brands");

            migrationBuilder.DropIndex(
                name: "ix_tool_types_company_id",
                table: "tool_types");

            migrationBuilder.DropIndex(
                name: "ix_tool_types_title_company_id",
                table: "tool_types");

            migrationBuilder.DropIndex(
                name: "ix_models_brand_id_tool_type_id_title_company_id",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_models_company_id",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_location_types_company_id",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_location_types_title_company_id",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_brands_company_id",
                table: "brands");

            migrationBuilder.DropIndex(
                name: "ix_brands_title_company_id",
                table: "brands");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "vehicle_models");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "vehicle_document_types");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "vehicle_categories");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "vehicle_brands");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_types");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "models");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "location_types");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "brands");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_models_vehicle_brand_id_vehicle_category_id_title",
                table: "vehicle_models",
                columns: new[] { "vehicle_brand_id", "vehicle_category_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_document_types_title",
                table: "vehicle_document_types",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_categories_title",
                table: "vehicle_categories",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_brands_title",
                table: "vehicle_brands",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_types_title",
                table: "tool_types",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_models_brand_id_tool_type_id_title",
                table: "models",
                columns: new[] { "brand_id", "tool_type_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_location_types_title",
                table: "location_types",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_brands_title",
                table: "brands",
                column: "title",
                unique: true);
        }
    }
}
