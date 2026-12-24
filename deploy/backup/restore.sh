#!/bin/bash
# restore.sh [копія] : відновлює копію в НОВУ базу й додає фото, яких бракує. Наявну базу не змінює.
set -euo pipefail

if [ $# -ne 1 ] || [ ! -f "/backups/db/$1.dump" ]; then
  echo "Скажіть, яку копію відновити: docker compose run --rm restore <назва>. Наявні:"
  for dump in /backups/db/20*.dump; do
    [ -f "$dump" ] && echo "  $(basename "$dump" .dump)  $(cat "$dump.txt" 2>/dev/null)"
  done
  exit 1
fi

(cd /backups/db && sha256sum -c --quiet "$1.dump.sha256")
db="toolsnap_$(printf '%s' "$1" | tr -c '0-9' '_')"
if [ -n "$(psql -X -d postgres -Atc "select 1 from pg_database where datname = '$db'")" ]; then
  echo "База $db уже є. Якщо вона не потрібна, видаліть її самі й повторіть."
  exit 1
fi

createdb -O toolsnap_api "$db"
pg_restore --exit-on-error -d "$db" "/backups/db/$1.dump"
psql -X -q -v ON_ERROR_STOP=1 -d "$db" -v db="$db" <<'SQL'
REVOKE ALL ON DATABASE :"db" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"db" TO toolsnap_api, toolsnap_notifications, toolsnap_detection;
SQL
cp -r --update=none --preserve=timestamps /backups/uploads/. /uploads/
# Сервіси працюють не від root; 1654 — користувач app в образах .NET.
chown -R 1654:1654 /uploads
chmod -R u=rwX,go= /uploads

echo "Відновлено в базу $db: $(cat "/backups/db/$1.dump.txt")."
echo "Далі в .env задайте POSTGRES_DB=$db і виконайте: docker compose up -d"
