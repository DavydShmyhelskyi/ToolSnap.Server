using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExtractFileMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "files",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    storage_key = table.Column<string>(type: "varchar(1000)", nullable: false),
                    original_name = table.Column<string>(type: "varchar(500)", nullable: false),
                    content_type = table.Column<string>(type: "varchar(255)", nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "timezone('utc', now())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_files", x => x.id);
                });

            migrationBuilder.AddColumn<Guid>(
                name: "file_id",
                table: "tool_photos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "file_id",
                table: "photos_for_detection",
                type: "uuid",
                nullable: true);

            // =====================================================================
            // Метадані файлів переїжджають у files. Ключ сховища будується за
            // тією ж схемою, що й раніше рахувався в коді (GetFilePath), тому
            // вже завантажені файли лишаються доступними за старими шляхами.
            // =====================================================================
            migrationBuilder.Sql(@"
                INSERT INTO files (id, storage_key, original_name, content_type, size_bytes, created_at)
                SELECT gen_random_uuid(),
                       'tools/' || tp.tool_id || '/' || tp.id ||
                           COALESCE(substring(tp.original_name from '\.[^.]*$'), ''),
                       tp.original_name,
                       'application/octet-stream',
                       0,
                       tp.upload_date
                FROM tool_photos tp;

                UPDATE tool_photos tp
                SET file_id = f.id
                FROM files f
                WHERE f.storage_key = 'tools/' || tp.tool_id || '/' || tp.id ||
                                      COALESCE(substring(tp.original_name from '\.[^.]*$'), '');

                INSERT INTO files (id, storage_key, original_name, content_type, size_bytes, created_at)
                SELECT gen_random_uuid(),
                       'detections/' || pd.photo_session_id || '/' || pd.id ||
                           COALESCE(substring(pd.original_name from '\.[^.]*$'), ''),
                       pd.original_name,
                       'application/octet-stream',
                       0,
                       pd.upload_date
                FROM photos_for_detection pd;

                UPDATE photos_for_detection pd
                SET file_id = f.id
                FROM files f
                WHERE f.storage_key = 'detections/' || pd.photo_session_id || '/' || pd.id ||
                                      COALESCE(substring(pd.original_name from '\.[^.]*$'), '');
            ");

            migrationBuilder.AlterColumn<Guid>(
                name: "file_id",
                table: "tool_photos",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "file_id",
                table: "photos_for_detection",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "original_name",
                table: "tool_photos");

            migrationBuilder.DropColumn(
                name: "original_name",
                table: "photos_for_detection");

            migrationBuilder.CreateIndex(
                name: "ix_tool_photos_file_id",
                table: "tool_photos",
                column: "file_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_photos_for_detection_file_id",
                table: "photos_for_detection",
                column: "file_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_files_storage_key",
                table: "files",
                column: "storage_key",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_photos_for_detection_files_file_id",
                table: "photos_for_detection",
                column: "file_id",
                principalTable: "files",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tool_photos_files_file_id",
                table: "tool_photos",
                column: "file_id",
                principalTable: "files",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_photos_for_detection_files_file_id",
                table: "photos_for_detection");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_photos_files_file_id",
                table: "tool_photos");

            migrationBuilder.DropTable(
                name: "files");

            migrationBuilder.DropIndex(
                name: "ix_tool_photos_file_id",
                table: "tool_photos");

            migrationBuilder.DropIndex(
                name: "ix_photos_for_detection_file_id",
                table: "photos_for_detection");

            migrationBuilder.DropColumn(
                name: "file_id",
                table: "tool_photos");

            migrationBuilder.DropColumn(
                name: "file_id",
                table: "photos_for_detection");

            migrationBuilder.AddColumn<string>(
                name: "original_name",
                table: "tool_photos",
                type: "varchar(500)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "original_name",
                table: "photos_for_detection",
                type: "varchar(500)",
                nullable: false,
                defaultValue: "");
        }
    }
}
