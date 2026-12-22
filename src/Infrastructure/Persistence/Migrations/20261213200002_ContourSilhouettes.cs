using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContourSilhouettes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000003"),
                column: "path",
                value: "M 94 46 L 94 34 L 76 30 L 64 16 L 36 16 L 22 30 L 6 34 L 6 46 L 94 46 Z M 82 46 C 82 42.7 79.3 40 76 40 C 72.7 40 70 42.7 70 46 C 70 49.3 72.7 52 76 52 C 79.3 52 82 49.3 82 46 Z M 30 46 C 30 42.7 27.3 40 24 40 C 20.7 40 18 42.7 18 46 C 18 49.3 20.7 52 24 52 C 27.3 52 30 49.3 30 46 Z");

            migrationBuilder.UpdateData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000007"),
                column: "path",
                value: "M 96 44 L 96 12 L 38 12 L 38 44 Z M 36 44 L 36 20 L 16 20 L 4 32 L 4 44 Z M 30 24 L 18 24 L 10 32 L 30 32 Z M 88 46 C 88 42.7 85.3 40 82 40 C 78.7 40 76 42.7 76 46 C 76 49.3 78.7 52 82 52 C 85.3 52 88 49.3 88 46 Z M 72 46 C 72 42.7 69.3 40 66 40 C 62.7 40 60 42.7 60 46 C 60 49.3 62.7 52 66 52 C 69.3 52 72 49.3 72 46 Z M 24 46 C 24 42.7 21.3 40 18 40 C 14.7 40 12 42.7 12 46 C 12 49.3 14.7 52 18 52 C 21.3 52 24 49.3 24 46 Z");

            migrationBuilder.UpdateData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000011"),
                column: "path",
                value: "M 94 46 L 94 14 L 32 14 L 18 28 L 6 34 L 6 46 Z M 34 18 L 22 28 L 34 28 Z M 60 14 L 60 46 M 82 46 C 82 42.7 79.3 40 76 40 C 72.7 40 70 42.7 70 46 C 70 49.3 72.7 52 76 52 C 79.3 52 82 49.3 82 46 Z M 28 46 C 28 42.7 25.3 40 22 40 C 18.7 40 16 42.7 16 46 C 16 49.3 18.7 52 22 52 C 25.3 52 28 49.3 28 46 Z");

            migrationBuilder.InsertData(
                table: "contours",
                columns: new[] { "id", "created_at", "kind", "path", "side", "title" },
                values: new object[,]
                {
                    { new Guid("c0000000-0000-4000-8000-000000000022"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 8 20 L 68 20 L 68 40 L 8 28 Z M 8 28 L 13 33 L 16 29 L 21 35 L 24 31 L 29 36 L 32 32 L 37 38 L 40 34 L 45 39 L 48 35 L 53 41 L 56 37 L 61 43 L 64 39 L 68 40 M 68 16 L 86 14 L 94 22 L 92 44 L 82 48 L 68 44 Z M 74 24 L 86 24 L 84 38 L 74 36 Z", "any", "Пила" },
                    { new Guid("c0000000-0000-4000-8000-000000000023"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 10 27 L 68 27 L 68 33 L 10 33 Z M 10 26 L 34 26 L 34 34 L 10 34 Z M 68 16 L 84 16 L 84 46 L 68 46 Z M 68 16 L 64 10 L 76 10 L 84 16", "any", "Молоток" },
                    { new Guid("c0000000-0000-4000-8000-000000000024"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 14 22 L 40 22 C 46 22 46 26 50 26 L 50 34 C 46 34 46 38 40 38 L 14 38 C 8 38 8 22 14 22 Z M 16 27 L 38 27 M 16 33 L 38 33 M 50 28 L 84 28 L 84 32 L 50 32 Z M 84 28 L 92 29 L 92 31 L 84 32 Z", "any", "Викрутка" },
                    { new Guid("c0000000-0000-4000-8000-000000000025"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 34 10 L 56 6 L 70 22 L 62 42 L 38 46 L 24 30 Z M 34 10 L 56 6 M 28 22 L 68 28 M 46 46 L 32 56 M 50 44 L 66 56 M 30 56 L 78 56 M 68 50 C 68 46.7 70.7 44 74 44 C 77.3 44 80 46.7 80 50 C 80 53.3 77.3 56 74 56 C 70.7 56 68 53.3 68 50 Z M 66 30 L 84 24", "any", "Бетономішалка" },
                    { new Guid("c0000000-0000-4000-8000-000000000026"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "tool", "M 8 10 L 24 8 L 28 20 L 12 24 Z M 26 18 L 78 46 M 24 21 L 76 49 M 42 27 L 50 14 L 58 20 L 52 32 M 70 46 C 74 36 90 40 92 52 L 72 52 Z M 76 52 L 68 58 M 84 52 L 92 58", "any", "Тример" },
                    { new Guid("c0000000-0000-4000-8000-000000000027"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 44 44 L 44 14 L 12 14 L 4 26 L 4 44 Z M 40 18 L 14 18 L 9 26 L 40 26 Z M 94 38 L 44 38 L 44 44 L 94 44 Z M 76 34 L 60 34 L 60 38 L 76 38 Z M 90 48 C 90 44.7 87.3 42 84 42 C 80.7 42 78 44.7 78 48 C 78 51.3 80.7 54 84 54 C 87.3 54 90 51.3 90 48 Z M 74 48 C 74 44.7 71.3 42 68 42 C 64.7 42 62 44.7 62 48 C 62 51.3 64.7 54 68 54 C 71.3 54 74 51.3 74 48 Z M 22 48 C 22 44.7 19.3 42 16 42 C 12.7 42 10 44.7 10 48 C 10 51.3 12.7 54 16 54 C 19.3 54 22 51.3 22 48 Z", "left", "Сідловий тягач" },
                    { new Guid("c0000000-0000-4000-8000-000000000028"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 56 44 L 56 14 L 88 14 L 96 26 L 96 44 Z M 60 18 L 86 18 L 91 26 L 60 26 Z M 6 38 L 56 38 L 56 44 L 6 44 Z M 24 34 L 40 34 L 40 38 L 24 38 Z M 10 48 C 10 44.7 12.7 42 16 42 C 19.3 42 22 44.7 22 48 C 22 51.3 19.3 54 16 54 C 12.7 54 10 51.3 10 48 Z M 26 48 C 26 44.7 28.7 42 32 42 C 35.3 42 38 44.7 38 48 C 38 51.3 35.3 54 32 54 C 28.7 54 26 51.3 26 48 Z M 78 48 C 78 44.7 80.7 42 84 42 C 87.3 42 90 44.7 90 48 C 90 51.3 87.3 54 84 54 C 80.7 54 78 51.3 78 48 Z", "right", "Сідловий тягач" },
                    { new Guid("c0000000-0000-4000-8000-000000000029"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 96 16 L 36 16 L 40 38 L 88 38 Z M 94 22 L 38 22 M 92 38 L 36 38 L 36 44 L 92 44 Z M 34 44 L 34 18 L 12 18 L 4 30 L 4 44 Z M 30 22 L 14 22 L 9 30 L 30 30 Z M 86 48 C 86 44.7 83.3 42 80 42 C 76.7 42 74 44.7 74 48 C 74 51.3 76.7 54 80 54 C 83.3 54 86 51.3 86 48 Z M 70 48 C 70 44.7 67.3 42 64 42 C 60.7 42 58 44.7 58 48 C 58 51.3 60.7 54 64 54 C 67.3 54 70 51.3 70 48 Z M 22 48 C 22 44.7 19.3 42 16 42 C 12.7 42 10 44.7 10 48 C 10 51.3 12.7 54 16 54 C 19.3 54 22 51.3 22 48 Z", "left", "Самоскид" },
                    { new Guid("c0000000-0000-4000-8000-000000000030"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 4 16 L 64 16 L 60 38 L 12 38 Z M 6 22 L 62 22 M 8 38 L 64 38 L 64 44 L 8 44 Z M 66 44 L 66 18 L 88 18 L 96 30 L 96 44 Z M 70 22 L 86 22 L 91 30 L 70 30 Z M 14 48 C 14 44.7 16.7 42 20 42 C 23.3 42 26 44.7 26 48 C 26 51.3 23.3 54 20 54 C 16.7 54 14 51.3 14 48 Z M 30 48 C 30 44.7 32.7 42 36 42 C 39.3 42 42 44.7 42 48 C 42 51.3 39.3 54 36 54 C 32.7 54 30 51.3 30 48 Z M 78 48 C 78 44.7 80.7 42 84 42 C 87.3 42 90 44.7 90 48 C 90 51.3 87.3 54 84 54 C 80.7 54 78 51.3 78 48 Z", "right", "Самоскид" },
                    { new Guid("c0000000-0000-4000-8000-000000000031"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 86 16 L 26 16 L 26 42 L 86 42 Z M 86 24 L 26 24 M 26 40 L 6 46 M 12 46 L 12 54 M 76 48 C 76 44.7 73.3 42 70 42 C 66.7 42 64 44.7 64 48 C 64 51.3 66.7 54 70 54 C 73.3 54 76 51.3 76 48 Z M 48 48 C 48 44.7 45.3 42 42 42 C 38.7 42 36 44.7 36 48 C 36 51.3 38.7 54 42 54 C 45.3 54 48 51.3 48 48 Z", "left", "Причіп" },
                    { new Guid("c0000000-0000-4000-8000-000000000032"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 14 16 L 74 16 L 74 42 L 14 42 Z M 14 24 L 74 24 M 74 40 L 94 46 M 88 46 L 88 54 M 24 48 C 24 44.7 26.7 42 30 42 C 33.3 42 36 44.7 36 48 C 36 51.3 33.3 54 30 54 C 26.7 54 24 51.3 24 48 Z M 52 48 C 52 44.7 54.7 42 58 42 C 61.3 42 64 44.7 64 48 C 64 51.3 61.3 54 58 54 C 54.7 54 52 51.3 52 48 Z", "right", "Причіп" },
                    { new Guid("c0000000-0000-4000-8000-000000000033"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 96 12 L 4 12 L 4 40 L 96 40 Z M 96 36 L 4 36 M 24 40 L 24 54 M 28 54 L 20 54 M 92 48 C 92 44.7 89.3 42 86 42 C 82.7 42 80 44.7 80 48 C 80 51.3 82.7 54 86 54 C 89.3 54 92 51.3 92 48 Z M 78 48 C 78 44.7 75.3 42 72 42 C 68.7 42 66 44.7 66 48 C 66 51.3 68.7 54 72 54 C 75.3 54 78 51.3 78 48 Z M 64 48 C 64 44.7 61.3 42 58 42 C 54.7 42 52 44.7 52 48 C 52 51.3 54.7 54 58 54 C 61.3 54 64 51.3 64 48 Z", "left", "Напівпричіп" },
                    { new Guid("c0000000-0000-4000-8000-000000000034"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 4 12 L 96 12 L 96 40 L 4 40 Z M 4 36 L 96 36 M 76 40 L 76 54 M 72 54 L 80 54 M 8 48 C 8 44.7 10.7 42 14 42 C 17.3 42 20 44.7 20 48 C 20 51.3 17.3 54 14 54 C 10.7 54 8 51.3 8 48 Z M 22 48 C 22 44.7 24.7 42 28 42 C 31.3 42 34 44.7 34 48 C 34 51.3 31.3 54 28 54 C 24.7 54 22 51.3 22 48 Z M 36 48 C 36 44.7 38.7 42 42 42 C 45.3 42 48 44.7 48 48 C 48 51.3 45.3 54 42 54 C 38.7 54 36 51.3 36 48 Z", "right", "Напівпричіп" },
                    { new Guid("c0000000-0000-4000-8000-000000000035"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 94 36 L 32 36 L 32 44 L 94 44 Z M 30 44 L 30 24 L 12 24 L 4 36 L 4 44 Z M 26 28 L 14 28 L 9 36 L 26 36 Z M 82 26 L 60 26 L 60 36 L 82 36 Z M 78 26 L 74 22 L 10 6 L 8 10 L 66 28 Z M 10 10 L 10 18 M 90 44 L 90 56 M 94 56 L 86 56 M 38 44 L 38 56 M 42 56 L 34 56 M 84 48 C 84 44.7 81.3 42 78 42 C 74.7 42 72 44.7 72 48 C 72 51.3 74.7 54 78 54 C 81.3 54 84 51.3 84 48 Z M 66 48 C 66 44.7 63.3 42 60 42 C 56.7 42 54 44.7 54 48 C 54 51.3 56.7 54 60 54 C 63.3 54 66 51.3 66 48 Z M 22 48 C 22 44.7 19.3 42 16 42 C 12.7 42 10 44.7 10 48 C 10 51.3 12.7 54 16 54 C 19.3 54 22 51.3 22 48 Z", "left", "Автокран" },
                    { new Guid("c0000000-0000-4000-8000-000000000036"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 36 L 68 36 L 68 44 L 6 44 Z M 70 44 L 70 24 L 88 24 L 96 36 L 96 44 Z M 74 28 L 86 28 L 91 36 L 74 36 Z M 18 26 L 40 26 L 40 36 L 18 36 Z M 22 26 L 26 22 L 90 6 L 92 10 L 34 28 Z M 90 10 L 90 18 M 10 44 L 10 56 M 6 56 L 14 56 M 62 44 L 62 56 M 58 56 L 66 56 M 16 48 C 16 44.7 18.7 42 22 42 C 25.3 42 28 44.7 28 48 C 28 51.3 25.3 54 22 54 C 18.7 54 16 51.3 16 48 Z M 34 48 C 34 44.7 36.7 42 40 42 C 43.3 42 46 44.7 46 48 C 46 51.3 43.3 54 40 54 C 36.7 54 34 51.3 34 48 Z M 78 48 C 78 44.7 80.7 42 84 42 C 87.3 42 90 44.7 90 48 C 90 51.3 87.3 54 84 54 C 80.7 54 78 51.3 78 48 Z", "right", "Автокран" },
                    { new Guid("c0000000-0000-4000-8000-000000000037"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 94 36 L 32 36 L 32 44 L 94 44 Z M 30 44 L 30 22 L 12 22 L 4 34 L 4 44 Z M 26 26 L 14 26 L 9 34 L 26 34 Z M 48 28 L 36 28 L 36 36 L 48 36 Z M 44 28 L 40 26 L 66 14 L 68 18 Z M 68 18 L 66 14 L 34 6 L 32 10 Z M 32 4 L 20 4 L 20 14 L 32 14 Z M 86 48 C 86 44.7 83.3 42 80 42 C 76.7 42 74 44.7 74 48 C 74 51.3 76.7 54 80 54 C 83.3 54 86 51.3 86 48 Z M 70 48 C 70 44.7 67.3 42 64 42 C 60.7 42 58 44.7 58 48 C 58 51.3 60.7 54 64 54 C 67.3 54 70 51.3 70 48 Z M 22 48 C 22 44.7 19.3 42 16 42 C 12.7 42 10 44.7 10 48 C 10 51.3 12.7 54 16 54 C 19.3 54 22 51.3 22 48 Z", "left", "Автовишка" },
                    { new Guid("c0000000-0000-4000-8000-000000000038"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 36 L 68 36 L 68 44 L 6 44 Z M 70 44 L 70 22 L 88 22 L 96 34 L 96 44 Z M 74 26 L 86 26 L 91 34 L 74 34 Z M 52 28 L 64 28 L 64 36 L 52 36 Z M 56 28 L 60 26 L 34 14 L 32 18 Z M 32 18 L 34 14 L 66 6 L 68 10 Z M 68 4 L 80 4 L 80 14 L 68 14 Z M 14 48 C 14 44.7 16.7 42 20 42 C 23.3 42 26 44.7 26 48 C 26 51.3 23.3 54 20 54 C 16.7 54 14 51.3 14 48 Z M 30 48 C 30 44.7 32.7 42 36 42 C 39.3 42 42 44.7 42 48 C 42 51.3 39.3 54 36 54 C 32.7 54 30 51.3 30 48 Z M 78 48 C 78 44.7 80.7 42 84 42 C 87.3 42 90 44.7 90 48 C 90 51.3 87.3 54 84 54 C 80.7 54 78 51.3 78 48 Z", "right", "Автовишка" },
                    { new Guid("c0000000-0000-4000-8000-000000000039"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 94 38 L 34 38 L 34 44 L 94 44 Z M 32 44 L 32 18 L 12 18 L 4 30 L 4 44 Z M 28 22 L 14 22 L 9 30 L 28 30 Z M 90 20 C 76 6 52 8 38 20 L 42 34 C 56 42 76 40 86 32 Z M 76 12 L 68 38 M 58 10 L 50 38 M 90 20 L 94 30 L 88 34 M 88 48 C 88 44.7 85.3 42 82 42 C 78.7 42 76 44.7 76 48 C 76 51.3 78.7 54 82 54 C 85.3 54 88 51.3 88 48 Z M 72 48 C 72 44.7 69.3 42 66 42 C 62.7 42 60 44.7 60 48 C 60 51.3 62.7 54 66 54 C 69.3 54 72 51.3 72 48 Z M 22 48 C 22 44.7 19.3 42 16 42 C 12.7 42 10 44.7 10 48 C 10 51.3 12.7 54 16 54 C 19.3 54 22 51.3 22 48 Z", "left", "Бетонозмішувач" },
                    { new Guid("c0000000-0000-4000-8000-000000000040"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 38 L 66 38 L 66 44 L 6 44 Z M 68 44 L 68 18 L 88 18 L 96 30 L 96 44 Z M 72 22 L 86 22 L 91 30 L 72 30 Z M 10 20 C 24 6 48 8 62 20 L 58 34 C 44 42 24 40 14 32 Z M 24 12 L 32 38 M 42 10 L 50 38 M 10 20 L 6 30 L 12 34 M 12 48 C 12 44.7 14.7 42 18 42 C 21.3 42 24 44.7 24 48 C 24 51.3 21.3 54 18 54 C 14.7 54 12 51.3 12 48 Z M 28 48 C 28 44.7 30.7 42 34 42 C 37.3 42 40 44.7 40 48 C 40 51.3 37.3 54 34 54 C 30.7 54 28 51.3 28 48 Z M 78 48 C 78 44.7 80.7 42 84 42 C 87.3 42 90 44.7 90 48 C 90 51.3 87.3 54 84 54 C 80.7 54 78 51.3 78 48 Z", "right", "Бетонозмішувач" },
                    { new Guid("c0000000-0000-4000-8000-000000000041"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 85 42 L 45 42 C 41.1 42 38 45.1 38 49 C 38 52.9 41.1 56 45 56 L 85 56 C 88.9 56 92 52.9 92 49 C 92 45.1 88.9 42 85 42 Z M 88.9 49 C 88.9 46.9 87.1 45.1 85 45.1 C 82.9 45.1 81.1 46.9 81.1 49 C 81.1 51.1 82.9 52.9 85 52.9 C 87.1 52.9 88.9 51.1 88.9 49 Z M 48.9 49 C 48.9 46.9 47.1 45.1 45 45.1 C 42.9 45.1 41.1 46.9 41.1 49 C 41.1 51.1 42.9 52.9 45 52.9 C 47.1 52.9 48.9 51.1 48.9 49 Z M 90 42 L 90 24 L 74 24 L 74 14 L 52 14 L 50 28 L 42 30 L 42 42 Z M 70 18 L 56 18 L 56 30 L 70 30 Z M 48 30 L 30 6 L 24 8 L 42 34 Z M 30 6 L 24 8 L 12 34 L 17 36 Z M 17 34 L 4 36 L 8 50 L 18 46 Z", "left", "Екскаватор" },
                    { new Guid("c0000000-0000-4000-8000-000000000042"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 15 42 L 55 42 C 58.9 42 62 45.1 62 49 C 62 52.9 58.9 56 55 56 L 15 56 C 11.1 56 8 52.9 8 49 C 8 45.1 11.1 42 15 42 Z M 11.1 49 C 11.1 46.9 12.9 45.1 15 45.1 C 17.1 45.1 18.9 46.9 18.9 49 C 18.9 51.1 17.1 52.9 15 52.9 C 12.9 52.9 11.1 51.1 11.1 49 Z M 51.1 49 C 51.1 46.9 52.9 45.1 55 45.1 C 57.1 45.1 58.9 46.9 58.9 49 C 58.9 51.1 57.1 52.9 55 52.9 C 52.9 52.9 51.1 51.1 51.1 49 Z M 10 42 L 10 24 L 26 24 L 26 14 L 48 14 L 50 28 L 58 30 L 58 42 Z M 30 18 L 44 18 L 44 30 L 30 30 Z M 52 30 L 70 6 L 76 8 L 58 34 Z M 70 6 L 76 8 L 88 34 L 83 36 Z M 83 34 L 96 36 L 92 50 L 82 46 Z", "right", "Екскаватор" },
                    { new Guid("c0000000-0000-4000-8000-000000000043"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 70 38 L 70 12 L 44 12 L 40 28 L 24 28 L 22 38 Z M 66 16 L 48 16 L 48 28 L 66 28 Z M 24 34 L 10 40 L 12 44 L 24 38 Z M 14 36 L 3 36 L 3 50 L 12 50 Z M 70 30 L 86 8 L 91 11 L 74 36 Z M 86 8 L 91 11 L 96 36 L 92 37 Z M 97 35 L 87 38 L 90 46 L 97 44 Z M 76 44 C 76 37.4 70.6 32 64 32 C 57.4 32 52 37.4 52 44 C 52 50.6 57.4 56 64 56 C 70.6 56 76 50.6 76 44 Z M 68 44 C 68 41.8 66.2 40 64 40 C 61.8 40 60 41.8 60 44 C 60 46.2 61.8 48 64 48 C 66.2 48 68 46.2 68 44 Z M 36 48 C 36 43.6 32.4 40 28 40 C 23.6 40 20 43.6 20 48 C 20 52.4 23.6 56 28 56 C 32.4 56 36 52.4 36 48 Z", "left", "Екскаватор-навантажувач" },
                    { new Guid("c0000000-0000-4000-8000-000000000044"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 30 38 L 30 12 L 56 12 L 60 28 L 76 28 L 78 38 Z M 34 16 L 52 16 L 52 28 L 34 28 Z M 76 34 L 90 40 L 88 44 L 76 38 Z M 86 36 L 97 36 L 97 50 L 88 50 Z M 30 30 L 14 8 L 9 11 L 26 36 Z M 14 8 L 9 11 L 4 36 L 8 37 Z M 3 35 L 13 38 L 10 46 L 3 44 Z M 24 44 C 24 37.4 29.4 32 36 32 C 42.6 32 48 37.4 48 44 C 48 50.6 42.6 56 36 56 C 29.4 56 24 50.6 24 44 Z M 32 44 C 32 41.8 33.8 40 36 40 C 38.2 40 40 41.8 40 44 C 40 46.2 38.2 48 36 48 C 33.8 48 32 46.2 32 44 Z M 64 48 C 64 43.6 67.6 40 72 40 C 76.4 40 80 43.6 80 48 C 80 52.4 76.4 56 72 56 C 67.6 56 64 52.4 64 48 Z", "right", "Екскаватор-навантажувач" },
                    { new Guid("c0000000-0000-4000-8000-000000000045"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 81 38 L 37 38 C 32 38 28 42 28 47 C 28 52 32 56 37 56 L 81 56 C 86 56 90 52 90 47 C 90 42 86 38 81 38 Z M 85.9 47 C 85.9 44.3 83.7 42 81 42 C 78.3 42 76.1 44.3 76.1 47 C 76.1 49.7 78.3 52 81 52 C 83.7 52 85.9 49.7 85.9 47 Z M 42 47 C 42 44.3 39.7 42 37 42 C 34.3 42 32 44.3 32 47 C 32 49.7 34.3 52 37 52 C 39.7 52 42 49.7 42 47 Z M 86 38 L 86 12 L 60 12 L 56 26 L 30 26 L 30 38 Z M 82 16 L 64 16 L 64 28 L 82 28 Z M 38 26 L 38 16 M 34 46 L 14 46 M 14 24 L 6 24 L 4 40 L 6 56 L 14 56 Z", "left", "Бульдозер" },
                    { new Guid("c0000000-0000-4000-8000-000000000046"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 19 38 L 63 38 C 68 38 72 42 72 47 C 72 52 68 56 63 56 L 19 56 C 14 56 10 52 10 47 C 10 42 14 38 19 38 Z M 14.1 47 C 14.1 44.3 16.3 42 19 42 C 21.7 42 23.9 44.3 23.9 47 C 23.9 49.7 21.7 52 19 52 C 16.3 52 14.1 49.7 14.1 47 Z M 58 47 C 58 44.3 60.3 42 63 42 C 65.7 42 68 44.3 68 47 C 68 49.7 65.7 52 63 52 C 60.3 52 58 49.7 58 47 Z M 14 38 L 14 12 L 40 12 L 44 26 L 70 26 L 70 38 Z M 18 16 L 36 16 L 36 28 L 18 28 Z M 62 26 L 62 16 M 66 46 L 86 46 M 86 24 L 94 24 L 96 40 L 94 56 L 86 56 Z", "right", "Бульдозер" },
                    { new Guid("c0000000-0000-4000-8000-000000000047"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 92 38 L 92 24 L 70 24 L 70 10 L 48 10 L 44 28 L 32 30 L 32 38 Z M 66 14 L 50 14 L 50 28 L 66 28 Z M 44 32 L 20 40 L 22 44 L 44 38 Z M 22 30 L 4 46 L 4 52 L 22 52 Z M 89 44 C 89 37.9 84.1 33 78 33 C 71.9 33 67 37.9 67 44 C 67 50.1 71.9 55 78 55 C 84.1 55 89 50.1 89 44 Z M 82 44 C 82 41.8 80.2 40 78 40 C 75.8 40 74 41.8 74 44 C 74 46.2 75.8 48 78 48 C 80.2 48 82 46.2 82 44 Z M 49 44 C 49 37.9 44.1 33 38 33 C 31.9 33 27 37.9 27 44 C 27 50.1 31.9 55 38 55 C 44.1 55 49 50.1 49 44 Z M 42 44 C 42 41.8 40.2 40 38 40 C 35.8 40 34 41.8 34 44 C 34 46.2 35.8 48 38 48 C 40.2 48 42 46.2 42 44 Z", "left", "Фронтальний навантажувач" },
                    { new Guid("c0000000-0000-4000-8000-000000000048"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 8 38 L 8 24 L 30 24 L 30 10 L 52 10 L 56 28 L 68 30 L 68 38 Z M 34 14 L 50 14 L 50 28 L 34 28 Z M 56 32 L 80 40 L 78 44 L 56 38 Z M 78 30 L 96 46 L 96 52 L 78 52 Z M 11 44 C 11 37.9 15.9 33 22 33 C 28.1 33 33 37.9 33 44 C 33 50.1 28.1 55 22 55 C 15.9 55 11 50.1 11 44 Z M 18 44 C 18 41.8 19.8 40 22 40 C 24.2 40 26 41.8 26 44 C 26 46.2 24.2 48 22 48 C 19.8 48 18 46.2 18 44 Z M 51 44 C 51 37.9 55.9 33 62 33 C 68.1 33 73 37.9 73 44 C 73 50.1 68.1 55 62 55 C 55.9 55 51 50.1 51 44 Z M 58 44 C 58 41.8 59.8 40 62 40 C 64.2 40 66 41.8 66 44 C 66 46.2 64.2 48 62 48 C 59.8 48 58 46.2 58 44 Z", "right", "Фронтальний навантажувач" },
                    { new Guid("c0000000-0000-4000-8000-000000000049"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 94 36 L 94 24 L 76 24 L 76 10 L 58 10 L 54 30 L 12 26 L 6 38 L 10 40 L 14 32 L 56 38 Z M 72 14 L 60 14 L 60 26 L 72 26 Z M 44 36 L 42 44 M 52 44 L 30 40 L 28 50 L 50 54 Z M 96 46 C 96 41.6 92.4 38 88 38 C 83.6 38 80 41.6 80 46 C 80 50.4 83.6 54 88 54 C 92.4 54 96 50.4 96 46 Z M 78 46 C 78 41.6 74.4 38 70 38 C 65.6 38 62 41.6 62 46 C 62 50.4 65.6 54 70 54 C 74.4 54 78 50.4 78 46 Z M 18 46 C 18 41.6 14.4 38 10 38 C 5.6 38 2 41.6 2 46 C 2 50.4 5.6 54 10 54 C 14.4 54 18 50.4 18 46 Z", "left", "Автогрейдер" },
                    { new Guid("c0000000-0000-4000-8000-000000000050"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 6 36 L 6 24 L 24 24 L 24 10 L 42 10 L 46 30 L 88 26 L 94 38 L 90 40 L 86 32 L 44 38 Z M 28 14 L 40 14 L 40 26 L 28 26 Z M 56 36 L 58 44 M 48 44 L 70 40 L 72 50 L 50 54 Z M 4 46 C 4 41.6 7.6 38 12 38 C 16.4 38 20 41.6 20 46 C 20 50.4 16.4 54 12 54 C 7.6 54 4 50.4 4 46 Z M 22 46 C 22 41.6 25.6 38 30 38 C 34.4 38 38 41.6 38 46 C 38 50.4 34.4 54 30 54 C 25.6 54 22 50.4 22 46 Z M 82 46 C 82 41.6 85.6 38 90 38 C 94.4 38 98 41.6 98 46 C 98 50.4 94.4 54 90 54 C 85.6 54 82 50.4 82 46 Z", "right", "Автогрейдер" },
                    { new Guid("c0000000-0000-4000-8000-000000000051"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 88 34 L 88 24 L 70 24 L 70 8 L 42 8 L 38 24 L 28 24 L 28 32 L 56 34 Z M 66 12 L 46 12 L 46 24 L 66 24 Z M 41 42 C 41 33.7 34.3 27 26 27 C 17.7 27 11 33.7 11 42 C 11 50.3 17.7 57 26 57 C 34.3 57 41 50.3 41 42 Z M 30 42 C 30 39.8 28.2 38 26 38 C 23.8 38 22 39.8 22 42 C 22 44.2 23.8 46 26 46 C 28.2 46 30 44.2 30 42 Z M 87 46 C 87 39.9 82.1 35 76 35 C 69.9 35 65 39.9 65 46 C 65 52.1 69.9 57 76 57 C 82.1 57 87 52.1 87 46 Z M 79 46 C 79 44.3 77.7 43 76 43 C 74.3 43 73 44.3 73 46 C 73 47.7 74.3 49 76 49 C 77.7 49 79 47.7 79 46 Z", "left", "Каток" },
                    { new Guid("c0000000-0000-4000-8000-000000000052"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 12 34 L 12 24 L 30 24 L 30 8 L 58 8 L 62 24 L 72 24 L 72 32 L 44 34 Z M 34 12 L 54 12 L 54 24 L 34 24 Z M 59 42 C 59 33.7 65.7 27 74 27 C 82.3 27 89 33.7 89 42 C 89 50.3 82.3 57 74 57 C 65.7 57 59 50.3 59 42 Z M 70 42 C 70 39.8 71.8 38 74 38 C 76.2 38 78 39.8 78 42 C 78 44.2 76.2 46 74 46 C 71.8 46 70 44.2 70 42 Z M 13 46 C 13 39.9 17.9 35 24 35 C 30.1 35 35 39.9 35 46 C 35 52.1 30.1 57 24 57 C 17.9 57 13 52.1 13 46 Z M 21 46 C 21 44.3 22.3 43 24 43 C 25.7 43 27 44.3 27 46 C 27 47.7 25.7 49 24 49 C 22.3 49 21 47.7 21 46 Z", "right", "Каток" },
                    { new Guid("c0000000-0000-4000-8000-000000000053"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 78 32 L 78 8 L 46 8 L 42 28 L 14 30 L 14 44 L 52 44 Z M 74 12 L 50 12 L 50 28 L 74 28 Z M 30 30 L 30 14 M 89 42 C 89 33.7 82.3 27 74 27 C 65.7 27 59 33.7 59 42 C 59 50.3 65.7 57 74 57 C 82.3 57 89 50.3 89 42 Z M 80 42 C 80 38.7 77.3 36 74 36 C 70.7 36 68 38.7 68 42 C 68 45.3 70.7 48 74 48 C 77.3 48 80 45.3 80 42 Z M 31 47 C 31 42 27 38 22 38 C 17 38 13 42 13 47 C 13 52 17 56 22 56 C 27 56 31 52 31 47 Z M 25 47 C 25 45.3 23.7 44 22 44 C 20.3 44 19 45.3 19 47 C 19 48.7 20.3 50 22 50 C 23.7 50 25 48.7 25 47 Z", "left", "Трактор" },
                    { new Guid("c0000000-0000-4000-8000-000000000054"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 22 32 L 22 8 L 54 8 L 58 28 L 86 30 L 86 44 L 48 44 Z M 26 12 L 50 12 L 50 28 L 26 28 Z M 70 30 L 70 14 M 11 42 C 11 33.7 17.7 27 26 27 C 34.3 27 41 33.7 41 42 C 41 50.3 34.3 57 26 57 C 17.7 57 11 50.3 11 42 Z M 20 42 C 20 38.7 22.7 36 26 36 C 29.3 36 32 38.7 32 42 C 32 45.3 29.3 48 26 48 C 22.7 48 20 45.3 20 42 Z M 69 47 C 69 42 73 38 78 38 C 83 38 87 42 87 47 C 87 52 83 56 78 56 C 73 56 69 52 69 47 Z M 75 47 C 75 45.3 76.3 44 78 44 C 79.7 44 81 45.3 81 47 C 81 48.7 79.7 50 78 50 C 76.3 50 75 48.7 75 47 Z", "right", "Трактор" },
                    { new Guid("c0000000-0000-4000-8000-000000000055"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 22 10 L 78 10 L 78 44 L 22 44 Z M 50 44 L 50 54 M 24 44 L 34 44 L 34 56 L 24 56 Z M 66 44 L 76 44 L 76 56 L 66 56 Z", "front", "Причіп" },
                    { new Guid("c0000000-0000-4000-8000-000000000056"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 22 10 L 78 10 L 78 44 L 22 44 Z M 50 10 L 50 44 M 26 38 L 32 38 L 32 42 L 26 42 Z M 68 38 L 74 38 L 74 42 L 68 42 Z M 24 44 L 34 44 L 34 56 L 24 56 Z M 66 44 L 76 44 L 76 56 L 66 56 Z", "back", "Причіп" },
                    { new Guid("c0000000-0000-4000-8000-000000000057"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 24 40 L 36 40 L 36 56 L 24 56 Z M 64 40 L 76 40 L 76 56 L 64 56 Z M 28 22 L 72 22 L 72 40 L 28 40 Z M 32 8 L 52 8 L 52 22 L 32 22 Z M 58 40 L 58 6 L 68 6 L 68 40 Z M 56 40 L 70 40 L 68 50 L 58 50 Z", "front", "Екскаватор" },
                    { new Guid("c0000000-0000-4000-8000-000000000058"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 24 40 L 36 40 L 36 56 L 24 56 Z M 64 40 L 76 40 L 76 56 L 64 56 Z M 28 18 L 72 18 L 72 40 L 28 40 Z M 34 8 L 66 8 L 66 18 L 34 18 Z M 32 26 L 40 26 L 40 32 L 32 32 Z M 60 26 L 68 26 L 68 32 L 60 32 Z", "back", "Екскаватор" },
                    { new Guid("c0000000-0000-4000-8000-000000000059"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 34 8 L 66 8 L 66 32 L 34 32 Z M 38 12 L 62 12 L 62 24 L 38 24 Z M 24 30 L 36 30 L 36 48 L 24 48 Z M 64 30 L 76 30 L 76 48 L 64 48 Z M 6 36 L 94 36 L 92 56 L 8 56 Z", "front", "Бульдозер" },
                    { new Guid("c0000000-0000-4000-8000-000000000060"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 34 8 L 66 8 L 66 32 L 34 32 Z M 38 12 L 62 12 L 62 24 L 38 24 Z M 36 32 L 64 32 L 64 44 L 36 44 Z M 20 28 L 36 28 L 36 56 L 20 56 Z M 64 28 L 80 28 L 80 56 L 64 56 Z", "back", "Бульдозер" },
                    { new Guid("c0000000-0000-4000-8000-000000000061"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 34 6 L 66 6 L 66 30 L 34 30 Z M 38 10 L 62 10 L 62 24 L 38 24 Z M 40 30 L 60 30 L 60 48 L 40 48 Z M 40 36 L 60 36 M 40 42 L 60 42 M 20 30 L 34 30 L 34 56 L 20 56 Z M 66 30 L 80 30 L 80 56 L 66 56 Z", "front", "Трактор" },
                    { new Guid("c0000000-0000-4000-8000-000000000062"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 34 6 L 66 6 L 66 30 L 34 30 Z M 38 10 L 62 10 L 62 24 L 38 24 Z M 36 30 L 64 30 L 64 44 L 36 44 Z M 16 24 L 34 24 L 34 56 L 16 56 Z M 66 24 L 84 24 L 84 56 L 66 56 Z", "back", "Трактор" },
                    { new Guid("c0000000-0000-4000-8000-000000000063"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 34 6 L 66 6 L 66 28 L 34 28 Z M 38 10 L 62 10 L 62 22 L 38 22 Z M 22 28 L 78 28 L 78 36 L 22 36 Z M 14 36 L 86 36 L 86 56 L 14 56 Z", "front", "Каток" },
                    { new Guid("c0000000-0000-4000-8000-000000000064"), new DateTime(2026, 12, 12, 0, 0, 0, 0, DateTimeKind.Utc), "vehicle", "M 34 6 L 66 6 L 66 28 L 34 28 Z M 38 10 L 62 10 L 62 22 L 38 22 Z M 26 28 L 74 28 L 74 38 L 26 38 Z M 14 38 L 86 38 L 86 56 L 14 56 Z M 30 30 L 38 30 L 38 34 L 30 34 Z M 62 30 L 70 30 L 70 34 L 62 34 Z", "back", "Каток" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000022"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000023"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000024"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000025"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000026"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000027"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000028"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000029"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000030"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000031"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000032"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000033"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000034"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000035"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000036"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000037"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000038"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000039"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000040"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000041"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000042"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000043"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000044"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000045"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000046"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000047"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000048"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000049"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000050"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000051"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000052"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000053"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000054"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000055"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000056"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000057"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000058"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000059"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000060"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000061"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000062"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000063"));

            migrationBuilder.DeleteData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000064"));

            migrationBuilder.UpdateData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000003"),
                column: "path",
                value: "M 6 46 L 6 34 L 24 30 L 36 16 L 64 16 L 78 30 L 94 34 L 94 46 L 6 46 Z M 18 46 C 18 42.7 20.7 40 24 40 C 27.3 40 30 42.7 30 46 C 30 49.3 27.3 52 24 52 C 20.7 52 18 49.3 18 46 Z M 70 46 C 70 42.7 72.7 40 76 40 C 79.3 40 82 42.7 82 46 C 82 49.3 79.3 52 76 52 C 72.7 52 70 49.3 70 46 Z");

            migrationBuilder.UpdateData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000007"),
                column: "path",
                value: "M 4 44 L 4 12 L 62 12 L 62 44 Z M 64 44 L 64 20 L 84 20 L 96 32 L 96 44 Z M 70 24 L 82 24 L 90 32 L 70 32 Z M 12 46 C 12 42.7 14.7 40 18 40 C 21.3 40 24 42.7 24 46 C 24 49.3 21.3 52 18 52 C 14.7 52 12 49.3 12 46 Z M 28 46 C 28 42.7 30.7 40 34 40 C 37.3 40 40 42.7 40 46 C 40 49.3 37.3 52 34 52 C 30.7 52 28 49.3 28 46 Z M 76 46 C 76 42.7 78.7 40 82 40 C 85.3 40 88 42.7 88 46 C 88 49.3 85.3 52 82 52 C 78.7 52 76 49.3 76 46 Z");

            migrationBuilder.UpdateData(
                table: "contours",
                keyColumn: "id",
                keyValue: new Guid("c0000000-0000-4000-8000-000000000011"),
                column: "path",
                value: "M 6 46 L 6 14 L 68 14 L 82 28 L 94 34 L 94 46 Z M 66 18 L 78 28 L 66 28 Z M 40 14 L 40 46 M 18 46 C 18 42.7 20.7 40 24 40 C 27.3 40 30 42.7 30 46 C 30 49.3 27.3 52 24 52 C 20.7 52 18 49.3 18 46 Z M 72 46 C 72 42.7 74.7 40 78 40 C 81.3 40 84 42.7 84 46 C 84 49.3 81.3 52 78 52 C 74.7 52 72 49.3 72 46 Z");
        }
    }
}
