#!/bin/sh
# Виконується один раз, коли том бази порожній (docker-entrypoint-initdb.d).
# Окремі ролі з мінімальними правами: API — власник схеми (робить міграції), сервіси лише
# підключаються. Права на таблиці видає deploy/db/grants.sql після міграцій API.
set -eu

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
    -v db="$POSTGRES_DB" \
    -v api_pw="$API_DB_PASSWORD" \
    -v notifications_pw="$NOTIFICATIONS_DB_PASSWORD" \
    -v detection_pw="$DETECTION_DB_PASSWORD" <<'SQL'
CREATE ROLE toolsnap_api LOGIN PASSWORD :'api_pw';
CREATE ROLE toolsnap_notifications LOGIN PASSWORD :'notifications_pw';
CREATE ROLE toolsnap_detection LOGIN PASSWORD :'detection_pw';

ALTER DATABASE :"db" OWNER TO toolsnap_api;
ALTER SCHEMA public OWNER TO toolsnap_api;

REVOKE ALL ON DATABASE :"db" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"db" TO toolsnap_api, toolsnap_notifications, toolsnap_detection;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO toolsnap_notifications, toolsnap_detection;
SQL
