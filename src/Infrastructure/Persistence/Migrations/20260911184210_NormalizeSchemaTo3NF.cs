using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeSchemaTo3NF : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // =====================================================================
            // ПЕРЕНЕСЕННЯ ДАНИХ, частина 1 - зчитуємо те, що зараз буде прибрано.
            // =====================================================================

            // Довідники стають глобальними (company_id зникає), тому однакові
            // назви з різних компаній зливаємо в один рядок, а посилання
            // перенаправляємо на нього - інакше глобальний UNIQUE(title) впаде.
            migrationBuilder.Sql(@"
                CREATE TEMP TABLE _mig_brand_remap AS
                SELECT b.id AS old_id, k.keep_id
                FROM brands b
                JOIN (SELECT title, MIN(id::text)::uuid AS keep_id FROM brands GROUP BY title) k
                  ON k.title = b.title
                WHERE b.id <> k.keep_id;

                UPDATE models         m SET brand_id = r.keep_id FROM _mig_brand_remap r WHERE m.brand_id = r.old_id;
                UPDATE tools          t SET brand_id = r.keep_id FROM _mig_brand_remap r WHERE t.brand_id = r.old_id;
                UPDATE detected_tools d SET brand_id = r.keep_id FROM _mig_brand_remap r WHERE d.brand_id = r.old_id;
                DELETE FROM brands WHERE id IN (SELECT old_id FROM _mig_brand_remap);

                CREATE TEMP TABLE _mig_type_remap AS
                SELECT t.id AS old_id, k.keep_id
                FROM tool_types t
                JOIN (SELECT title, MIN(id::text)::uuid AS keep_id FROM tool_types GROUP BY title) k
                  ON k.title = t.title
                WHERE t.id <> k.keep_id;

                UPDATE tools          t SET tool_type_id = r.keep_id FROM _mig_type_remap r WHERE t.tool_type_id = r.old_id;
                UPDATE detected_tools d SET tool_type_id = r.keep_id FROM _mig_type_remap r WHERE d.tool_type_id = r.old_id;
                DELETE FROM tool_types WHERE id IN (SELECT old_id FROM _mig_type_remap);

                CREATE TEMP TABLE _mig_status_remap AS
                SELECT s.id AS old_id, k.keep_id
                FROM tool_statuses s
                JOIN (SELECT title, MIN(id::text)::uuid AS keep_id FROM tool_statuses GROUP BY title) k
                  ON k.title = s.title
                WHERE s.id <> k.keep_id;

                UPDATE tools t SET tool_status_id = r.keep_id FROM _mig_status_remap r WHERE t.tool_status_id = r.old_id;
                DELETE FROM tool_statuses WHERE id IN (SELECT old_id FROM _mig_status_remap);

                CREATE TEMP TABLE _mig_loctype_remap AS
                SELECT lt.id AS old_id, k.keep_id
                FROM location_types lt
                JOIN (SELECT title, MIN(id::text)::uuid AS keep_id FROM location_types GROUP BY title) k
                  ON k.title = lt.title
                WHERE lt.id <> k.keep_id;

                UPDATE locations l SET location_type_id = r.keep_id FROM _mig_loctype_remap r WHERE l.location_type_id = r.old_id;
                DELETE FROM location_types WHERE id IN (SELECT old_id FROM _mig_loctype_remap);
            ");

            // Знімок каталожних колонок, які зараз будуть видалені: з нього
            // нижче відновлюємо models.tool_type_id, tools.model_id і текстові
            // поля детекцій.
            migrationBuilder.Sql(@"
                CREATE TEMP TABLE _mig_tool_cat AS
                SELECT id, tool_type_id, brand_id, model_id FROM tools;

                CREATE TEMP TABLE _mig_det_cat AS
                SELECT d.id, d.tool_type_id, d.brand_id, d.model_id,
                       tt.title AS type_title, b.title AS brand_title, m.title AS model_title
                FROM detected_tools d
                LEFT JOIN tool_types tt ON tt.id = d.tool_type_id
                LEFT JOIN brands     b  ON b.id  = d.brand_id
                LEFT JOIN models     m  ON m.id  = d.model_id;

                -- Тип моделі беремо з інструмента, що нею користується, інакше з детекції.
                CREATE TEMP TABLE _mig_model_type AS
                SELECT m.id AS model_id,
                       COALESCE(
                         (SELECT t.tool_type_id FROM tools t
                           WHERE t.model_id = m.id AND t.tool_type_id IS NOT NULL LIMIT 1),
                         (SELECT d.tool_type_id FROM detected_tools d
                           WHERE d.model_id = m.id AND d.tool_type_id IS NOT NULL LIMIT 1)
                       ) AS tool_type_id
                FROM models m;
            ");


            migrationBuilder.DropForeignKey(
                name: "fk_brands_companies_company_id",
                table: "brands");

            migrationBuilder.DropForeignKey(
                name: "fk_detected_tools_brands_brand_id",
                table: "detected_tools");

            migrationBuilder.DropForeignKey(
                name: "fk_detected_tools_companies_company_id",
                table: "detected_tools");

            migrationBuilder.DropForeignKey(
                name: "fk_detected_tools_tool_types_tool_type_id",
                table: "detected_tools");

            migrationBuilder.DropForeignKey(
                name: "fk_location_types_companies_company_id",
                table: "location_types");

            migrationBuilder.DropForeignKey(
                name: "fk_models_brands_brand_id",
                table: "models");

            migrationBuilder.DropForeignKey(
                name: "fk_models_companies_company_id",
                table: "models");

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
                name: "fk_tool_liabilities_tools_tool_id",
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
                name: "fk_tool_transfers_tools_tool_id",
                table: "tool_transfers");

            migrationBuilder.DropForeignKey(
                name: "fk_tool_types_companies_company_id",
                table: "tool_types");

            migrationBuilder.DropForeignKey(
                name: "fk_tools_brands_brand_id",
                table: "tools");

            migrationBuilder.DropForeignKey(
                name: "fk_tools_models_model_id",
                table: "tools");

            migrationBuilder.DropForeignKey(
                name: "fk_tools_tool_types_tool_type_id",
                table: "tools");

            migrationBuilder.DropIndex(
                name: "ix_tools_brand_id",
                table: "tools");

            migrationBuilder.DropIndex(
                name: "ix_tools_tool_type_id",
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
                name: "ix_tool_transfers_to_user_id",
                table: "tool_transfers");

            migrationBuilder.DropIndex(
                name: "ix_tool_transfers_tool_id",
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
                name: "ix_tool_liabilities_tool_id",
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
                name: "ix_models_brand_id",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_models_company_id",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_models_company_id_title",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_location_types_company_id",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_location_types_company_id_title",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_detected_tools_brand_id",
                table: "detected_tools");

            migrationBuilder.DropIndex(
                name: "ix_detected_tools_company_id",
                table: "detected_tools");

            migrationBuilder.DropIndex(
                name: "ix_detected_tools_tool_type_id",
                table: "detected_tools");

            migrationBuilder.DropIndex(
                name: "ix_brands_company_id",
                table: "brands");

            migrationBuilder.DropIndex(
                name: "ix_brands_company_id_title",
                table: "brands");

            migrationBuilder.DropColumn(
                name: "brand_id",
                table: "tools");

            migrationBuilder.DropColumn(
                name: "tool_type_id",
                table: "tools");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_types");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_transfers");

            migrationBuilder.DropColumn(
                name: "tool_id",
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
                name: "tool_id",
                table: "tool_liabilities");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "tool_assignments");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "photos_for_detection");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "location_types");

            migrationBuilder.DropColumn(
                name: "brand_id",
                table: "detected_tools");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "detected_tools");

            migrationBuilder.DropColumn(
                name: "tool_type_id",
                table: "detected_tools");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "brands");

            // EF згенерував тут RenameColumn(company_id -> tool_type_id): це
            // помилка автогенерації (в company_id лежать id компаній, а не типів),
            // тому колонку прибираємо, а tool_type_id додаємо порожньою і
            // заповнюємо нижче з фактичних даних.
            migrationBuilder.DropColumn(
                name: "company_id",
                table: "models");

            migrationBuilder.RenameColumn(
                name: "assigned_at",
                table: "tool_liabilities",
                newName: "created_at");

            migrationBuilder.AddColumn<decimal>(
                name: "compensation_amount",
                table: "tool_liabilities",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "note",
                table: "tool_liabilities",
                type: "varchar(1000)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "status",
                table: "tool_liabilities",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_generic",
                table: "models",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "brand_text",
                table: "detected_tools",
                type: "varchar(255)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "model_text",
                table: "detected_tools",
                type: "varchar(500)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "type_text",
                table: "detected_tools",
                type: "varchar(255)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "tool_type_id",
                table: "models",
                type: "uuid",
                nullable: true);

            // =====================================================================
            // ПЕРЕНЕСЕННЯ ДАНИХ, частина 2 - заповнюємо нові колонки.
            // =====================================================================

            // Бренд-заглушка для моделей без бренду і тип-заглушка для моделей,
            // тип яких нізвідки взяти (модель ніде не використовувалась).
            migrationBuilder.Sql(@"
                INSERT INTO brands (id, title)
                SELECT gen_random_uuid(), 'generic'
                WHERE NOT EXISTS (SELECT 1 FROM brands WHERE title = 'generic');

                INSERT INTO tool_types (id, title)
                SELECT gen_random_uuid(), 'unknown'
                WHERE EXISTS (SELECT 1 FROM _mig_model_type WHERE tool_type_id IS NULL)
                  AND NOT EXISTS (SELECT 1 FROM tool_types WHERE title = 'unknown');

                UPDATE models m
                SET tool_type_id = COALESCE(s.tool_type_id,
                                            (SELECT id FROM tool_types WHERE title = 'unknown' LIMIT 1))
                FROM _mig_model_type s
                WHERE s.model_id = m.id;

                UPDATE models
                SET brand_id = (SELECT id FROM brands WHERE title = 'generic' LIMIT 1)
                WHERE brand_id IS NULL;
            ");

            // Узагальнена модель на кожну пару (бренд, тип), якої бракує
            // інструментам чи детекціям без моделі.
            migrationBuilder.Sql(@"
                INSERT INTO models (id, title, brand_id, tool_type_id, is_generic)
                SELECT gen_random_uuid(), tt.title || ' (generic)', b.id, tt.id, true
                FROM (
                    SELECT DISTINCT tool_type_id,
                           COALESCE(brand_id, (SELECT id FROM brands WHERE title = 'generic' LIMIT 1)) AS brand_id
                    FROM _mig_tool_cat
                    WHERE model_id IS NULL AND tool_type_id IS NOT NULL
                    UNION
                    SELECT DISTINCT tool_type_id,
                           COALESCE(brand_id, (SELECT id FROM brands WHERE title = 'generic' LIMIT 1)) AS brand_id
                    FROM _mig_det_cat
                    WHERE model_id IS NULL AND tool_type_id IS NOT NULL
                ) need
                JOIN tool_types tt ON tt.id = need.tool_type_id
                JOIN brands     b  ON b.id  = need.brand_id
                WHERE NOT EXISTS (
                    SELECT 1 FROM models m
                    WHERE m.brand_id = b.id AND m.tool_type_id = tt.id AND m.is_generic
                );
            ");

            // Інструменти без моделі отримують узагальнену модель свого типу;
            // після цього model_id можна робити NOT NULL.
            migrationBuilder.Sql(@"
                UPDATE tools t
                SET model_id = m.id
                FROM _mig_tool_cat c
                JOIN brands gb ON gb.title = 'generic'
                JOIN models m  ON m.tool_type_id = c.tool_type_id
                              AND m.brand_id = COALESCE(c.brand_id, gb.id)
                              AND m.is_generic
                WHERE t.id = c.id AND c.model_id IS NULL;

                -- Інструмент без типу й моделі (некоректні дані) прив'язуємо до
                -- узагальненої моделі типу 'unknown', щоб не втратити рядок.
                INSERT INTO tool_types (id, title)
                SELECT gen_random_uuid(), 'unknown'
                WHERE EXISTS (SELECT 1 FROM tools WHERE model_id IS NULL)
                  AND NOT EXISTS (SELECT 1 FROM tool_types WHERE title = 'unknown');

                INSERT INTO models (id, title, brand_id, tool_type_id, is_generic)
                SELECT gen_random_uuid(), 'unknown (generic)',
                       (SELECT id FROM brands WHERE title = 'generic' LIMIT 1),
                       (SELECT id FROM tool_types WHERE title = 'unknown' LIMIT 1),
                       true
                WHERE EXISTS (SELECT 1 FROM tools WHERE model_id IS NULL)
                  AND NOT EXISTS (
                        SELECT 1 FROM models m
                        WHERE m.is_generic
                          AND m.brand_id = (SELECT id FROM brands WHERE title = 'generic' LIMIT 1)
                          AND m.tool_type_id = (SELECT id FROM tool_types WHERE title = 'unknown' LIMIT 1));

                UPDATE tools SET model_id = (
                    SELECT m.id FROM models m
                    WHERE m.is_generic
                      AND m.brand_id = (SELECT id FROM brands WHERE title = 'generic' LIMIT 1)
                      AND m.tool_type_id = (SELECT id FROM tool_types WHERE title = 'unknown' LIMIT 1)
                    LIMIT 1)
                WHERE model_id IS NULL;
            ");

            // Детекції: сира відповідь ШІ переїжджає в текстові колонки, а
            // нерозпізнана модель - на узагальнену модель свого типу.
            migrationBuilder.Sql(@"
                UPDATE detected_tools d
                SET type_text  = c.type_title,
                    brand_text = c.brand_title,
                    model_text = c.model_title
                FROM _mig_det_cat c
                WHERE c.id = d.id;

                UPDATE detected_tools d
                SET model_id = m.id
                FROM _mig_det_cat c
                JOIN brands gb ON gb.title = 'generic'
                JOIN models m  ON m.tool_type_id = c.tool_type_id
                              AND m.brand_id = COALESCE(c.brand_id, gb.id)
                              AND m.is_generic
                WHERE d.id = c.id AND c.model_id IS NULL AND c.tool_type_id IS NOT NULL;
            ");

            // Дублі моделей між компаніями (ключ тепер глобальний: бренд+тип+назва).
            migrationBuilder.Sql(@"
                CREATE TEMP TABLE _mig_model_remap AS
                SELECT m.id AS old_id, k.keep_id
                FROM models m
                JOIN (SELECT brand_id, tool_type_id, title, MIN(id::text)::uuid AS keep_id
                        FROM models GROUP BY brand_id, tool_type_id, title) k
                  ON k.brand_id = m.brand_id AND k.tool_type_id = m.tool_type_id AND k.title = m.title
                WHERE m.id <> k.keep_id;

                UPDATE tools          t SET model_id = r.keep_id FROM _mig_model_remap r WHERE t.model_id = r.old_id;
                UPDATE detected_tools d SET model_id = r.keep_id FROM _mig_model_remap r WHERE d.model_id = r.old_id;
                DELETE FROM models WHERE id IN (SELECT old_id FROM _mig_model_remap);
            ");

            // Статуси матеріальної відповідальності: усе закрите до цієї міграції
            // закривалось лише поверненням справного інструмента (Returned = 1),
            // решта лишається Open (0, значення за замовчуванням).
            migrationBuilder.Sql("UPDATE tool_liabilities SET status = 1 WHERE closed_at IS NOT NULL;");


            migrationBuilder.AlterColumn<Guid>(
                name: "model_id",
                table: "tools",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "brand_id",
                table: "models",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "tool_type_id",
                table: "models",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_types_title",
                table: "tool_types",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_transfers_inbox",
                table: "tool_transfers",
                columns: new[] { "to_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_tool_statuses_title",
                table: "tool_statuses",
                column: "title",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tool_liabilities_debt_open",
                table: "tool_liabilities",
                column: "status",
                filter: "closed_at IS NULL AND status IN (3, 4)");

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
                name: "ix_models_brand_id_tool_type_id",
                table: "models",
                columns: new[] { "brand_id", "tool_type_id" },
                unique: true,
                filter: "is_generic = true");

            migrationBuilder.CreateIndex(
                name: "ix_models_brand_id_tool_type_id_title",
                table: "models",
                columns: new[] { "brand_id", "tool_type_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_models_tool_type_id_brand_id",
                table: "models",
                columns: new[] { "tool_type_id", "brand_id" });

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

            migrationBuilder.AddForeignKey(
                name: "fk_models_brands_brand_id",
                table: "models",
                column: "brand_id",
                principalTable: "brands",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_models_tool_types_tool_type_id",
                table: "models",
                column: "tool_type_id",
                principalTable: "tool_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tools_models_model_id",
                table: "tools",
                column: "model_id",
                principalTable: "models",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(@"
                DROP TABLE IF EXISTS _mig_brand_remap;
                DROP TABLE IF EXISTS _mig_type_remap;
                DROP TABLE IF EXISTS _mig_status_remap;
                DROP TABLE IF EXISTS _mig_loctype_remap;
                DROP TABLE IF EXISTS _mig_model_remap;
                DROP TABLE IF EXISTS _mig_tool_cat;
                DROP TABLE IF EXISTS _mig_det_cat;
                DROP TABLE IF EXISTS _mig_model_type;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_models_brands_brand_id",
                table: "models");

            migrationBuilder.DropForeignKey(
                name: "fk_models_tool_types_tool_type_id",
                table: "models");

            migrationBuilder.DropForeignKey(
                name: "fk_tools_models_model_id",
                table: "tools");

            migrationBuilder.DropIndex(
                name: "ix_tool_types_title",
                table: "tool_types");

            migrationBuilder.DropIndex(
                name: "ix_tool_transfers_inbox",
                table: "tool_transfers");

            migrationBuilder.DropIndex(
                name: "ix_tool_statuses_title",
                table: "tool_statuses");

            migrationBuilder.DropIndex(
                name: "ix_tool_liabilities_debt_open",
                table: "tool_liabilities");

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
                name: "ix_models_brand_id_tool_type_id",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_models_brand_id_tool_type_id_title",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_models_tool_type_id_brand_id",
                table: "models");

            migrationBuilder.DropIndex(
                name: "ix_location_types_title",
                table: "location_types");

            migrationBuilder.DropIndex(
                name: "ix_brands_title",
                table: "brands");

            migrationBuilder.DropColumn(
                name: "compensation_amount",
                table: "tool_liabilities");

            migrationBuilder.DropColumn(
                name: "note",
                table: "tool_liabilities");

            migrationBuilder.DropColumn(
                name: "status",
                table: "tool_liabilities");

            migrationBuilder.DropColumn(
                name: "is_generic",
                table: "models");

            migrationBuilder.DropColumn(
                name: "brand_text",
                table: "detected_tools");

            migrationBuilder.DropColumn(
                name: "model_text",
                table: "detected_tools");

            migrationBuilder.DropColumn(
                name: "type_text",
                table: "detected_tools");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "tool_liabilities",
                newName: "assigned_at");

            // Дані відновити неможливо: company_id у моделях більше не існує,
            // колонка повертається порожньою (потрібен ручний backfill).
            migrationBuilder.DropColumn(
                name: "tool_type_id",
                table: "models");

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "models",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AlterColumn<Guid>(
                name: "model_id",
                table: "tools",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "brand_id",
                table: "tools",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "tool_type_id",
                table: "tools",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_types",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_transfers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tool_id",
                table: "tool_transfers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_statuses",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_photos",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_liabilities",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tool_id",
                table: "tool_liabilities",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "tool_assignments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "photos_for_detection",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AlterColumn<Guid>(
                name: "brand_id",
                table: "models",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "location_types",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "brand_id",
                table: "detected_tools",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "detected_tools",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tool_type_id",
                table: "detected_tools",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                table: "brands",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "ix_tools_brand_id",
                table: "tools",
                column: "brand_id");

            migrationBuilder.CreateIndex(
                name: "ix_tools_tool_type_id",
                table: "tools",
                column: "tool_type_id");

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
                name: "ix_tool_transfers_to_user_id",
                table: "tool_transfers",
                column: "to_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_transfers_tool_id",
                table: "tool_transfers",
                column: "tool_id");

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
                name: "ix_tool_liabilities_tool_id",
                table: "tool_liabilities",
                column: "tool_id");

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
                name: "ix_models_brand_id",
                table: "models",
                column: "brand_id");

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
                name: "ix_location_types_company_id",
                table: "location_types",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_location_types_company_id_title",
                table: "location_types",
                columns: new[] { "company_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_detected_tools_brand_id",
                table: "detected_tools",
                column: "brand_id");

            migrationBuilder.CreateIndex(
                name: "ix_detected_tools_company_id",
                table: "detected_tools",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_detected_tools_tool_type_id",
                table: "detected_tools",
                column: "tool_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_brands_company_id",
                table: "brands",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_brands_company_id_title",
                table: "brands",
                columns: new[] { "company_id", "title" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_brands_companies_company_id",
                table: "brands",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_detected_tools_brands_brand_id",
                table: "detected_tools",
                column: "brand_id",
                principalTable: "brands",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_detected_tools_companies_company_id",
                table: "detected_tools",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_detected_tools_tool_types_tool_type_id",
                table: "detected_tools",
                column: "tool_type_id",
                principalTable: "tool_types",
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
                name: "fk_models_brands_brand_id",
                table: "models",
                column: "brand_id",
                principalTable: "brands",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_models_companies_company_id",
                table: "models",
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
                name: "fk_tool_liabilities_tools_tool_id",
                table: "tool_liabilities",
                column: "tool_id",
                principalTable: "tools",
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
                name: "fk_tool_transfers_tools_tool_id",
                table: "tool_transfers",
                column: "tool_id",
                principalTable: "tools",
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
                name: "fk_tools_brands_brand_id",
                table: "tools",
                column: "brand_id",
                principalTable: "brands",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_tools_models_model_id",
                table: "tools",
                column: "model_id",
                principalTable: "models",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_tools_tool_types_tool_type_id",
                table: "tools",
                column: "tool_type_id",
                principalTable: "tool_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
