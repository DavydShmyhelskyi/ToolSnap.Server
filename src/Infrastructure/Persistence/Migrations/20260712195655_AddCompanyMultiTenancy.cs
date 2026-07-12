using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyMultiTenancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tool_types_title",
                table: "tool_types");

            migrationBuilder.DropIndex(
                name: "ix_tool_statuses_title",
                table: "tool_statuses");

            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_user_id_open",
                table: "tool_liabilities");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_user_id_active",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_models_title",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_locations_name",
                table: "locations");

            migrationBuilder.DropIndex(
                name: "ix_location_types_title",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_brands_title",
                table: "brands");

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "users",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tools",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_types",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_transfers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_statuses",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_photos",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_liabilities",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_assignments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "photos_for_detection",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "photo_sessions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "models",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "locations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "location_types",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "detected_tools",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "brands",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.CreateTable(
                name: "companies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "varchar(255)", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_companies", x => x.id);
                });

            // Existing rows are backfilled to this seed company via the column
            // defaults above; it must exist before the FKs attach.
            migrationBuilder.Sql(
                "INSERT INTO companies (id, name) VALUES ('11111111-1111-1111-1111-111111111111', 'Default Company');");

            migrationBuilder.CreateIndex(
                name: "ix_users_company_id",
                table: "users",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tools_company_id",
                table: "tools",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_types_company_id",
                table: "tool_types",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_types_company_id_title",
                table: "tool_types",
                columns: new[] { "company_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_transfers_company_id",
                table: "tool_transfers",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_statuses_company_id",
                table: "tool_statuses",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_statuses_company_id_title",
                table: "tool_statuses",
                columns: new[] { "company_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_photos_company_id",
                table: "tool_photos",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_company_id",
                table: "tool_liabilities",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_user_id_open",
                table: "tool_liabilities",
                columns: new[] { "company_id", "user_id" },
                filter: "closed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_company_id",
                table: "tool_assignments",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments",
                columns: new[] { "company_id", "tool_id" },
                filter: "returned_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_user_id_active",
                table: "tool_assignments",
                columns: new[] { "company_id", "user_id" },
                filter: "returned_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_photos_for_detection_company_id",
                table: "photos_for_detection",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_photo_sessions_company_id",
                table: "photo_sessions",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_models_company_id",
                table: "models",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_models_company_id_title",
                table: "models",
                columns: new[] { "company_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_locations_company_id",
                table: "locations",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_locations_company_id_name",
                table: "locations",
                columns: new[] { "company_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_location_types_company_id",
                table: "location_types",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_location_types_company_id_title",
                table: "location_types",
                columns: new[] { "company_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_detected_tools_company_id",
                table: "detected_tools",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_brands_company_id",
                table: "brands",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_brands_company_id_title",
                table: "brands",
                columns: new[] { "company_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_companies_name",
                table: "companies",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_brands_companies_company_id",
                table: "brands",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_detected_tools_companies_company_id",
                table: "detected_tools",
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
                name: "fk_locations_companies_company_id",
                table: "locations",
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
                name: "fk_photo_sessions_companies_company_id",
                table: "photo_sessions",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_photos_for_detection_companies_company_id",
                table: "photos_for_detection",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tool_assignments_companies_company_id",
                table: "tool_assignments",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tool_liabilities_companies_company_id",
                table: "tool_liabilities",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tool_photos_companies_company_id",
                table: "tool_photos",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tool_statuses_companies_company_id",
                table: "tool_statuses",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tool_transfers_companies_company_id",
                table: "tool_transfers",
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
                name: "fk_tools_companies_company_id",
                table: "tools",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_users_companies_company_id",
                table: "users",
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
                name: "fk_detected_tools_companies_company_id",
                table: "detected_tools");

            migrationBuilder.DropForeignKey(
                name: "fk_location_types_companies_company_id",
                table: "location_types");

            migrationBuilder.DropForeignKey(
                name: "fk_locations_companies_company_id",
                table: "locations");

            migrationBuilder.DropForeignKey(
                name: "fk_models_companies_company_id",
                table: "models");

            migrationBuilder.DropForeignKey(
                name: "fk_photo_sessions_companies_company_id",
                table: "photo_sessions");

            migrationBuilder.DropForeignKey(
                name: "fk_photos_for_detection_companies_company_id",
                table: "photos_for_detection");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_assignments_companies_company_id",
                table: "tool_assignments");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_liabilities_companies_company_id",
                table: "tool_liabilities");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_photos_companies_company_id",
                table: "tool_photos");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_statuses_companies_company_id",
                table: "tool_statuses");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_transfers_companies_company_id",
                table: "tool_transfers");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_types_companies_company_id",
                table: "tool_types");

            migrationBuilder.DropForeignKey(
                name: "fk_tools_companies_company_id",
                table: "tools");

            migrationBuilder.DropForeignKey(
                name: "fk_users_companies_company_id",
                table: "users");

            migrationBuilder.DropTable(
                name: "companies");

            migrationBuilder.DropIndex(
                name: "ix_users_company_id",
                table: "users");

            migrationBuilder.DropIndex(
                name: "ix_tools_company_id",
                table: "tools");

            migrationBuilder.DropIndex(
                name: "ix_tool_types_company_id",
                table: "tool_types");

            migrationBuilder.DropIndex(
                name: "ix_tool_types_company_id_title",
                table: "tool_types");

            migrationBuilder.DropIndex(
                name: "ix_tool_transfers_company_id",
                table: "tool_transfers");

            migrationBuilder.DropIndex(
                name: "ix_tool_statuses_company_id",
                table: "tool_statuses");

            migrationBuilder.DropIndex(
                name: "ix_tool_statuses_company_id_title",
                table: "tool_statuses");

            migrationBuilder.DropIndex(
                name: "ix_tool_photos_company_id",
                table: "tool_photos");

            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_company_id",
                table: "tool_liabilities");

            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_user_id_open",
                table: "tool_liabilities");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_company_id",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_tool_assignments_user_id_active",
                table: "tool_assignments");

            migrationBuilder.DropIndex(
                name: "ix_photos_for_detection_company_id",
                table: "photos_for_detection");

            migrationBuilder.DropIndex(
                name: "ix_photo_sessions_company_id",
                table: "photo_sessions");

            migrationBuilder.DropIndex(
                name: "ix_models_company_id",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_models_company_id_title",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_locations_company_id",
                table: "locations");

            migrationBuilder.DropIndex(
                name: "ix_locations_company_id_name",
                table: "locations");

            migrationBuilder.DropIndex(
                name: "ix_location_types_company_id",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_location_types_company_id_title",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_detected_tools_company_id",
                table: "detected_tools");

            migrationBuilder.DropIndex(
                name: "ix_brands_company_id",
                table: "brands");

            migrationBuilder.DropIndex(
                name: "ix_brands_company_id_title",
                table: "brands");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tools");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_types");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_transfers");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_statuses");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_photos");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_liabilities");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_assignments");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "photos_for_detection");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "photo_sessions");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "models");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "locations");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "location_types");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "detected_tools");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "brands");

            migrationBuilder.CreateIndex(
                name: "ix_tool_types_title",
                table: "tool_types",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_statuses_title",
                table: "tool_statuses",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_user_id_open",
                table: "tool_liabilities",
                column: "user_id",
                filter: "closed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_tool_id_active",
                table: "tool_assignments",
                column: "tool_id",
                filter: "returned_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tool_assignments_user_id_active",
                table: "tool_assignments",
                column: "user_id",
                filter: "returned_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_models_title",
                table: "models",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_locations_name",
                table: "locations",
                column: "name",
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
