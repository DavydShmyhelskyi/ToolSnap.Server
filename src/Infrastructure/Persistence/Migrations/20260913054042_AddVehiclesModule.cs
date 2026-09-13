using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVehiclesModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "vehicle_brands",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "varchar(255)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_brands", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "varchar(255)", nullable: false),
                    usage_unit = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_document_types",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "varchar(255)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_document_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_statuses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "varchar(255)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_statuses", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_models",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "varchar(255)", nullable: false),
                    vehicle_brand_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_generic = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_models", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_models_vehicle_brands_vehicle_brand_id",
                        column: x => x.vehicle_brand_id,
                        principalTable: "vehicle_brands",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_models_vehicle_categories_vehicle_category_id",
                        column: x => x.vehicle_category_id,
                        principalTable: "vehicle_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_model_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_status_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plate_number = table.Column<string>(type: "varchar(32)", nullable: true),
                    vin = table.Column<string>(type: "varchar(32)", nullable: true),
                    year_made = table.Column<int>(type: "integer", nullable: true),
                    price = table.Column<decimal>(type: "numeric(18,2)", nullable: false, defaultValue: 0m),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicles", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicles_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicles_vehicle_models_vehicle_model_id",
                        column: x => x.vehicle_model_id,
                        principalTable: "vehicle_models",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicles_vehicle_statuses_vehicle_status_id",
                        column: x => x.vehicle_status_id,
                        principalTable: "vehicle_statuses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "fuel_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fuel_kind = table.Column<int>(type: "integer", nullable: false),
                    liters = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    usage_at_event = table.Column<int>(type: "integer", nullable: true),
                    receipt_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    note = table.Column<string>(type: "varchar(1000)", nullable: true),
                    fueled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())"),
                    approved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fuel_logs", x => x.id);
                    table.ForeignKey(
                        name: "fk_fuel_logs_files_receipt_file_id",
                        column: x => x.receipt_file_id,
                        principalTable: "files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fuel_logs_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fuel_logs_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    taken_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    returned_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    taken_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())"),
                    returned_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    due_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_assignments_locations_returned_location_id",
                        column: x => x.returned_location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_vehicle_assignments_locations_taken_location_id",
                        column: x => x.taken_location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_assignments_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_assignments_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_couplings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tractor_vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trailer_vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coupled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())"),
                    uncoupled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_couplings", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_couplings_vehicles_tractor_vehicle_id",
                        column: x => x.tractor_vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_couplings_vehicles_trailer_vehicle_id",
                        column: x => x.trailer_vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_document_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "varchar(100)", nullable: true),
                    valid_from = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    valid_to = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_documents", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_documents_files_file_id",
                        column: x => x.file_id,
                        principalTable: "files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_vehicle_documents_vehicle_document_types_vehicle_document_t",
                        column: x => x.vehicle_document_type_id,
                        principalTable: "vehicle_document_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_documents_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_maintenance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    performed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    usage_at_event = table.Column<int>(type: "integer", nullable: true),
                    cost = table.Column<decimal>(type: "numeric(18,2)", nullable: false, defaultValue: 0m),
                    note = table.Column<string>(type: "varchar(1000)", nullable: true),
                    next_due_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    next_due_usage = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_maintenance", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_maintenance_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_photos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    photo_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    upload_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_photos", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_photos_files_file_id",
                        column: x => x.file_id,
                        principalTable: "files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_photos_photo_types_photo_type_id",
                        column: x => x.photo_type_id,
                        principalTable: "photo_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_photos_vehicles_vehicle_id",
                        column: x => x.vehicle_id,
                        principalTable: "vehicles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_transfers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    initiated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())"),
                    responded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vehicle_transfers", x => x.id);
                    table.ForeignKey(
                        name: "fk_vehicle_transfers_users_from_user_id",
                        column: x => x.from_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_transfers_users_to_user_id",
                        column: x => x.to_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vehicle_transfers_vehicle_assignments_vehicle_assignment_id",
                        column: x => x.vehicle_assignment_id,
                        principalTable: "vehicle_assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_fuel_logs_receipt_file_id",
                table: "fuel_logs",
                column: "receipt_file_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_fuel_logs_status",
                table: "fuel_logs",
                column: "status",
                filter: "status = 0");

            migrationBuilder.CreateIndex(
                name: "ix_fuel_logs_user_id",
                table: "fuel_logs",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_fuel_logs_vehicle_id",
                table: "fuel_logs",
                column: "vehicle_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_due_at",
                table: "vehicle_assignments",
                column: "due_at",
                filter: "returned_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_returned_location_id",
                table: "vehicle_assignments",
                column: "returned_location_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_taken_location_id",
                table: "vehicle_assignments",
                column: "taken_location_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_user_id",
                table: "vehicle_assignments",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_assignments_vehicle_id",
                table: "vehicle_assignments",
                column: "vehicle_id",
                unique: true,
                filter: "returned_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_brands_title",
                table: "vehicle_brands",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_categories_title",
                table: "vehicle_categories",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_couplings_tractor_vehicle_id",
                table: "vehicle_couplings",
                column: "tractor_vehicle_id",
                unique: true,
                filter: "uncoupled_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_couplings_trailer_vehicle_id",
                table: "vehicle_couplings",
                column: "trailer_vehicle_id",
                unique: true,
                filter: "uncoupled_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_document_types_title",
                table: "vehicle_document_types",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_documents_file_id",
                table: "vehicle_documents",
                column: "file_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_documents_valid_to",
                table: "vehicle_documents",
                column: "valid_to");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_documents_vehicle_document_type_id",
                table: "vehicle_documents",
                column: "vehicle_document_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_documents_vehicle_id",
                table: "vehicle_documents",
                column: "vehicle_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_maintenance_next_due_at",
                table: "vehicle_maintenance",
                column: "next_due_at");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_maintenance_vehicle_id",
                table: "vehicle_maintenance",
                column: "vehicle_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_models_vehicle_brand_id_vehicle_category_id",
                table: "vehicle_models",
                columns: new[] { "vehicle_brand_id", "vehicle_category_id" },
                unique: true,
                filter: "is_generic = true");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_models_vehicle_brand_id_vehicle_category_id_title",
                table: "vehicle_models",
                columns: new[] { "vehicle_brand_id", "vehicle_category_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_models_vehicle_category_id",
                table: "vehicle_models",
                column: "vehicle_category_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_photos_file_id",
                table: "vehicle_photos",
                column: "file_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_photos_photo_type_id",
                table: "vehicle_photos",
                column: "photo_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_photos_vehicle_id",
                table: "vehicle_photos",
                column: "vehicle_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_statuses_title",
                table: "vehicle_statuses",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_transfers_from_user_id",
                table: "vehicle_transfers",
                column: "from_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_transfers_to_user_id_status",
                table: "vehicle_transfers",
                columns: new[] { "to_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_transfers_vehicle_assignment_id",
                table: "vehicle_transfers",
                column: "vehicle_assignment_id",
                unique: true,
                filter: "status = 0");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_company_id",
                table: "vehicles",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_company_id_plate_number",
                table: "vehicles",
                columns: new[] { "company_id", "plate_number" },
                unique: true,
                filter: "plate_number IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_company_id_vin",
                table: "vehicles",
                columns: new[] { "company_id", "vin" },
                unique: true,
                filter: "vin IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_plate_number",
                table: "vehicles",
                column: "plate_number");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_vehicle_model_id",
                table: "vehicles",
                column: "vehicle_model_id");

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_vehicle_status_id",
                table: "vehicles",
                column: "vehicle_status_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fuel_logs");

            migrationBuilder.DropTable(
                name: "vehicle_couplings");

            migrationBuilder.DropTable(
                name: "vehicle_documents");

            migrationBuilder.DropTable(
                name: "vehicle_maintenance");

            migrationBuilder.DropTable(
                name: "vehicle_photos");

            migrationBuilder.DropTable(
                name: "vehicle_transfers");

            migrationBuilder.DropTable(
                name: "vehicle_document_types");

            migrationBuilder.DropTable(
                name: "vehicle_assignments");

            migrationBuilder.DropTable(
                name: "vehicles");

            migrationBuilder.DropTable(
                name: "vehicle_models");

            migrationBuilder.DropTable(
                name: "vehicle_statuses");

            migrationBuilder.DropTable(
                name: "vehicle_brands");

            migrationBuilder.DropTable(
                name: "vehicle_categories");
        }
    }
}
