START TRANSACTION;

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
            

ALTER TABLE brands DROP CONSTRAINT fk_brands_companies_company_id;

ALTER TABLE detected_tools DROP CONSTRAINT fk_detected_tools_brands_brand_id;

ALTER TABLE detected_tools DROP CONSTRAINT fk_detected_tools_companies_company_id;

ALTER TABLE detected_tools DROP CONSTRAINT fk_detected_tools_tool_types_tool_type_id;

ALTER TABLE location_types DROP CONSTRAINT fk_location_types_companies_company_id;

ALTER TABLE models DROP CONSTRAINT fk_models_brands_brand_id;

ALTER TABLE models DROP CONSTRAINT fk_models_companies_company_id;

ALTER TABLE photos_for_detection DROP CONSTRAINT fk_photos_for_detection_companies_company_id;

ALTER TABLE tool_assignments DROP CONSTRAINT fk_tool_assignments_companies_company_id;

ALTER TABLE tool_liabilities DROP CONSTRAINT fk_tool_liabilities_companies_company_id;

ALTER TABLE tool_liabilities DROP CONSTRAINT fk_tool_liabilities_tools_tool_id;

ALTER TABLE tool_photos DROP CONSTRAINT fk_tool_photos_companies_company_id;

ALTER TABLE tool_statuses DROP CONSTRAINT fk_tool_statuses_companies_company_id;

ALTER TABLE tool_transfers DROP CONSTRAINT fk_tool_transfers_companies_company_id;

ALTER TABLE tool_transfers DROP CONSTRAINT fk_tool_transfers_tools_tool_id;

ALTER TABLE tool_types DROP CONSTRAINT fk_tool_types_companies_company_id;

ALTER TABLE tools DROP CONSTRAINT fk_tools_brands_brand_id;

ALTER TABLE tools DROP CONSTRAINT fk_tools_models_model_id;

ALTER TABLE tools DROP CONSTRAINT fk_tools_tool_types_tool_type_id;

DROP INDEX ix_tools_brand_id;

DROP INDEX ix_tools_tool_type_id;

DROP INDEX ix_tool_types_company_id;

DROP INDEX ix_tool_types_company_id_title;

DROP INDEX ix_tool_transfers_company_id;

DROP INDEX ix_tool_transfers_to_user_id;

DROP INDEX ix_tool_transfers_tool_id;

DROP INDEX ix_tool_statuses_company_id;

DROP INDEX ix_tool_statuses_company_id_title;

DROP INDEX ix_tool_photos_company_id;

DROP INDEX ix_tool_liabilities_company_id;

DROP INDEX ix_tool_liabilities_tool_id;

DROP INDEX ix_tool_liabilities_user_id_open;

DROP INDEX ix_tool_assignments_company_id;

DROP INDEX ix_tool_assignments_tool_id_active;

DROP INDEX ix_tool_assignments_user_id_active;

DROP INDEX ix_photos_for_detection_company_id;

DROP INDEX ix_models_brand_id;

DROP INDEX ix_models_company_id;

DROP INDEX ix_models_company_id_title;

DROP INDEX ix_location_types_company_id;

DROP INDEX ix_location_types_company_id_title;

DROP INDEX ix_detected_tools_brand_id;

DROP INDEX ix_detected_tools_company_id;

DROP INDEX ix_detected_tools_tool_type_id;

DROP INDEX ix_brands_company_id;

DROP INDEX ix_brands_company_id_title;

ALTER TABLE tools DROP COLUMN brand_id;

ALTER TABLE tools DROP COLUMN tool_type_id;

ALTER TABLE tool_types DROP COLUMN company_id;

ALTER TABLE tool_transfers DROP COLUMN company_id;

ALTER TABLE tool_transfers DROP COLUMN tool_id;

ALTER TABLE tool_statuses DROP COLUMN company_id;

ALTER TABLE tool_photos DROP COLUMN company_id;

ALTER TABLE tool_liabilities DROP COLUMN company_id;

ALTER TABLE tool_liabilities DROP COLUMN tool_id;

ALTER TABLE tool_assignments DROP COLUMN company_id;

ALTER TABLE photos_for_detection DROP COLUMN company_id;

ALTER TABLE location_types DROP COLUMN company_id;

ALTER TABLE detected_tools DROP COLUMN brand_id;

ALTER TABLE detected_tools DROP COLUMN company_id;

ALTER TABLE detected_tools DROP COLUMN tool_type_id;

ALTER TABLE brands DROP COLUMN company_id;

ALTER TABLE models DROP COLUMN company_id;

ALTER TABLE tool_liabilities RENAME COLUMN assigned_at TO created_at;

ALTER TABLE tool_liabilities ADD compensation_amount numeric(18,2);

ALTER TABLE tool_liabilities ADD note varchar(1000);

ALTER TABLE tool_liabilities ADD status integer NOT NULL DEFAULT 0;

ALTER TABLE models ADD is_generic boolean NOT NULL DEFAULT FALSE;

ALTER TABLE detected_tools ADD brand_text varchar(255);

ALTER TABLE detected_tools ADD model_text varchar(500);

ALTER TABLE detected_tools ADD type_text varchar(255);

ALTER TABLE models ADD tool_type_id uuid;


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
            

UPDATE tool_liabilities SET status = 1 WHERE closed_at IS NOT NULL;

UPDATE tools SET model_id = '00000000-0000-0000-0000-000000000000' WHERE model_id IS NULL;
ALTER TABLE tools ALTER COLUMN model_id SET NOT NULL;
ALTER TABLE tools ALTER COLUMN model_id SET DEFAULT '00000000-0000-0000-0000-000000000000';

UPDATE models SET brand_id = '00000000-0000-0000-0000-000000000000' WHERE brand_id IS NULL;
ALTER TABLE models ALTER COLUMN brand_id SET NOT NULL;
ALTER TABLE models ALTER COLUMN brand_id SET DEFAULT '00000000-0000-0000-0000-000000000000';

UPDATE models SET tool_type_id = '00000000-0000-0000-0000-000000000000' WHERE tool_type_id IS NULL;
ALTER TABLE models ALTER COLUMN tool_type_id SET NOT NULL;
ALTER TABLE models ALTER COLUMN tool_type_id SET DEFAULT '00000000-0000-0000-0000-000000000000';

CREATE UNIQUE INDEX ix_tool_types_title ON tool_types (title);

CREATE INDEX ix_tool_transfers_inbox ON tool_transfers (to_user_id, status);

CREATE UNIQUE INDEX ix_tool_statuses_title ON tool_statuses (title);

CREATE INDEX ix_tool_liabilities_debt_open ON tool_liabilities (status) WHERE closed_at IS NULL AND status IN (3, 4);

CREATE INDEX ix_tool_liabilities_user_id_open ON tool_liabilities (user_id) WHERE closed_at IS NULL;

CREATE INDEX ix_tool_assignments_tool_id_active ON tool_assignments (tool_id) WHERE returned_at IS NULL;

CREATE INDEX ix_tool_assignments_user_id_active ON tool_assignments (user_id) WHERE returned_at IS NULL;

CREATE UNIQUE INDEX ix_models_brand_id_tool_type_id ON models (brand_id, tool_type_id) WHERE is_generic = true;

CREATE UNIQUE INDEX ix_models_brand_id_tool_type_id_title ON models (brand_id, tool_type_id, title);

CREATE INDEX ix_models_tool_type_id_brand_id ON models (tool_type_id, brand_id);

CREATE UNIQUE INDEX ix_location_types_title ON location_types (title);

CREATE UNIQUE INDEX ix_brands_title ON brands (title);

ALTER TABLE models ADD CONSTRAINT fk_models_brands_brand_id FOREIGN KEY (brand_id) REFERENCES brands (id) ON DELETE RESTRICT;

ALTER TABLE models ADD CONSTRAINT fk_models_tool_types_tool_type_id FOREIGN KEY (tool_type_id) REFERENCES tool_types (id) ON DELETE RESTRICT;

ALTER TABLE tools ADD CONSTRAINT fk_tools_models_model_id FOREIGN KEY (model_id) REFERENCES models (id) ON DELETE RESTRICT;


                DROP TABLE IF EXISTS _mig_brand_remap;
                DROP TABLE IF EXISTS _mig_type_remap;
                DROP TABLE IF EXISTS _mig_status_remap;
                DROP TABLE IF EXISTS _mig_loctype_remap;
                DROP TABLE IF EXISTS _mig_model_remap;
                DROP TABLE IF EXISTS _mig_tool_cat;
                DROP TABLE IF EXISTS _mig_det_cat;
                DROP TABLE IF EXISTS _mig_model_type;
            

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20260911184210_NormalizeSchemaTo3NF', '10.0.2');

COMMIT;

START TRANSACTION;
CREATE TABLE files (
    id uuid NOT NULL,
    storage_key varchar(1000) NOT NULL,
    original_name varchar(500) NOT NULL,
    content_type varchar(255) NOT NULL,
    size_bytes bigint NOT NULL,
    created_at timestamp with time zone NOT NULL DEFAULT (timezone('utc', now())),
    CONSTRAINT pk_files PRIMARY KEY (id)
);

ALTER TABLE tool_photos ADD file_id uuid;

ALTER TABLE photos_for_detection ADD file_id uuid;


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
            

UPDATE tool_photos SET file_id = '00000000-0000-0000-0000-000000000000' WHERE file_id IS NULL;
ALTER TABLE tool_photos ALTER COLUMN file_id SET NOT NULL;
ALTER TABLE tool_photos ALTER COLUMN file_id SET DEFAULT '00000000-0000-0000-0000-000000000000';

UPDATE photos_for_detection SET file_id = '00000000-0000-0000-0000-000000000000' WHERE file_id IS NULL;
ALTER TABLE photos_for_detection ALTER COLUMN file_id SET NOT NULL;
ALTER TABLE photos_for_detection ALTER COLUMN file_id SET DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE tool_photos DROP COLUMN original_name;

ALTER TABLE photos_for_detection DROP COLUMN original_name;

CREATE UNIQUE INDEX ix_tool_photos_file_id ON tool_photos (file_id);

CREATE UNIQUE INDEX ix_photos_for_detection_file_id ON photos_for_detection (file_id);

CREATE UNIQUE INDEX ix_files_storage_key ON files (storage_key);

ALTER TABLE photos_for_detection ADD CONSTRAINT fk_photos_for_detection_files_file_id FOREIGN KEY (file_id) REFERENCES files (id) ON DELETE RESTRICT;

ALTER TABLE tool_photos ADD CONSTRAINT fk_tool_photos_files_file_id FOREIGN KEY (file_id) REFERENCES files (id) ON DELETE RESTRICT;

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20260911185519_ExtractFileMetadata', '10.0.2');

COMMIT;

