using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceReferenceTitleUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                name: "ix_roles_title",
                table: "roles",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_photo_types_title",
                table: "photo_types",
                column: "title",
                unique: true);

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

            migrationBuilder.CreateIndex(
                name: "ix_action_types_title",
                table: "action_types",
                column: "title",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tool_types_title",
                table: "tool_types");

            migrationBuilder.DropIndex(
                name: "ix_tool_statuses_title",
                table: "tool_statuses");

            migrationBuilder.DropIndex(
                name: "ix_roles_title",
                table: "roles");

            migrationBuilder.DropIndex(
                name: "ix_photo_types_title",
                table: "photo_types");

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

            migrationBuilder.DropIndex(
                name: "ix_action_types_title",
                table: "action_types");
        }
    }
}
