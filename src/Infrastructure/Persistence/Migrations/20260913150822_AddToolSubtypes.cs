using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddToolSubtypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tool_subtype_id",
                table: "models",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tool_subtypes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "varchar(255)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tool_subtypes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_models_tool_subtype_id",
                table: "models",
                column: "tool_subtype_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_subtypes_title",
                table: "tool_subtypes",
                column: "title",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_models_tool_subtypes_tool_subtype_id",
                table: "models",
                column: "tool_subtype_id",
                principalTable: "tool_subtypes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // ---------------------------------------------------------------
            // Перенесення даних: колишні "типи" (електроінструмент /
            // бензоінструмент / ручний інструмент) насправді описували спосіб
            // приводу, тобто підтип. Справжній тип — це вид інструмента
            // (дриль, болгарка, перфоратор). Нижче переносимо наявні записи.
            // ---------------------------------------------------------------

            // 1. Підтипи зі старих значень.
            migrationBuilder.Sql(@"
                INSERT INTO tool_subtypes (id, title)
                SELECT gen_random_uuid(), v.t
                FROM (VALUES ('електричний'), ('бензиновий'), ('ручний')) AS v(t)
                WHERE NOT EXISTS (SELECT 1 FROM tool_subtypes s WHERE s.title = v.t);
            ");

            // 2. Кожна модель успадковує підтип зі свого старого типу.
            migrationBuilder.Sql(@"
                UPDATE models m
                SET tool_subtype_id = s.id
                FROM tool_types tt, tool_subtypes s
                WHERE m.tool_type_id = tt.id
                  AND m.tool_subtype_id IS NULL
                  AND (
                        (tt.title = 'електроінструмент'  AND s.title = 'електричний')
                     OR (tt.title = 'бензоінструмент'    AND s.title = 'бензиновий')
                     OR (tt.title = 'ручний інструмент'  AND s.title = 'ручний')
                  );
            ");

            // 3. Справжні типи інструмента.
            migrationBuilder.Sql(@"
                INSERT INTO tool_types (id, title)
                SELECT gen_random_uuid(), v.t
                FROM (VALUES
                        ('дриль'), ('шуруповерт'), ('перфоратор'), ('болгарка'),
                        ('пила'), ('молоток'), ('викрутка'), ('бетономішалка'), ('тример')
                     ) AS v(t)
                WHERE NOT EXISTS (SELECT 1 FROM tool_types x WHERE x.title = v.t);
            ");

            // 4. Перепризначення наявних моделей за назвою.
            migrationBuilder.Sql(@"
                UPDATE models m
                SET tool_type_id = nt.id
                FROM tool_types nt
                WHERE m.tool_type_id IN (
                        SELECT id FROM tool_types
                        WHERE title IN ('електроінструмент', 'бензоінструмент', 'ручний інструмент')
                      )
                  AND nt.title = CASE
                        WHEN m.title LIKE '%gsb%'        THEN 'дриль'
                        WHEN m.title LIKE '%hp488%'      THEN 'дриль'
                        WHEN m.title LIKE '%gws%'        THEN 'болгарка'
                        WHEN m.title LIKE '%hr2470%'     THEN 'перфоратор'
                        WHEN m.title LIKE '%dcd778%'     THEN 'шуруповерт'
                        WHEN m.title LIKE '%ea3203%'     THEN 'пила'
                        WHEN m.title LIKE '%em2650%'     THEN 'тример'
                        WHEN m.title LIKE '%dwht51054%'  THEN 'молоток'
                        WHEN m.title LIKE '%set 40%'     THEN 'викрутка'
                        WHEN m.title LIKE '%дриль%'      THEN 'дриль'
                        WHEN m.title LIKE '%болгарк%'    THEN 'болгарка'
                        WHEN m.title LIKE '%перфоратор%' THEN 'перфоратор'
                        WHEN m.title LIKE '%пил%'        THEN 'пила'
                        WHEN m.title LIKE '%молот%'      THEN 'молоток'
                        WHEN m.title LIKE '%бетон%'      THEN 'бетономішалка'
                        ELSE NULL
                      END;
            ");

            // 5. Службові (generic) моделі старих типів більше не потрібні —
            //    сидер створить нові під нові типи. Видаляємо лише ті, на які
            //    ніщо не посилається.
            migrationBuilder.Sql(@"
                DELETE FROM models m
                WHERE m.is_generic = true
                  AND m.tool_type_id IN (
                        SELECT id FROM tool_types
                        WHERE title IN ('електроінструмент', 'бензоінструмент', 'ручний інструмент')
                      )
                  AND NOT EXISTS (SELECT 1 FROM tools t WHERE t.model_id = m.id)
                  AND NOT EXISTS (SELECT 1 FROM detected_tools d WHERE d.model_id = m.id);
            ");

            // 6. Старі типи прибираємо, лише якщо на них уже ніхто не вказує.
            //    Якщо якась модель не впізналась на кроці 4 — тип лишається,
            //    і її можна перепризначити вручну в адмінці.
            migrationBuilder.Sql(@"
                DELETE FROM tool_types tt
                WHERE tt.title IN ('електроінструмент', 'бензоінструмент', 'ручний інструмент')
                  AND NOT EXISTS (SELECT 1 FROM models m WHERE m.tool_type_id = tt.id);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Увага: відкат повертає лише схему. Старі типи-«за приводом»
            // відновити неможливо — перенесення даних незворотне.
            migrationBuilder.DropForeignKey(
                name: "fk_models_tool_subtypes_tool_subtype_id",
                table: "models");

            migrationBuilder.DropTable(
                name: "tool_subtypes");

            migrationBuilder.DropIndex(
                name: "ix_models_tool_subtype_id",
                table: "models");

            migrationBuilder.DropColumn(
                name: "tool_subtype_id",
                table: "models");
        }
    }
}
