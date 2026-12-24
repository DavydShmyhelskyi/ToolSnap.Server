#!/bin/bash
# Одна копія: база в /backups/db/<дата>.dump, фото в /backups/uploads (додаються лише нові).
# Успіх — лише коли копію бази справді відновлено в тимчасову базу. Запускає schedule.sh.
set -euo pipefail
umask 077
export LC_ALL=C

mkdir -p /backups/db /backups/uploads
exec 9>/backups/.lock
flock -n 9 || { echo "Інша копія ще виконується."; exit 1; }

stamp="$(date +%Y-%m-%d_%H%M%S)"
dump="/backups/db/$stamp.dump"
check="toolsnap_backup_check"
trap 'dropdb --if-exists --force "$check" >/dev/null 2>&1 || true' EXIT

# Спершу база, потім фото: файл записується раніше за рядок, що на нього посилається,
# тож усе, про що знає копія бази, у теці фото вже є.
pg_dump -Fc -f /backups/db/unfinished.partial

# Файли в системі не змінюються, тому інший розмір означає обірване копіювання.
# З копії фото не зникають, навіть якщо їх видалили в системі: це захист від помилкового видалення.
sizes() { (cd "$1" && find . -type f ! -name '*.partial' -printf '%s\t%P\n' | sort); }
sizes /uploads > /tmp/source
sizes /backups/uploads > /tmp/mirror
comm -23 /tmp/source /tmp/mirror | cut -f2- > /tmp/new
# Файл могли видалити просто зараз: через нього копія не має зірватися.
tar -C /uploads --ignore-failed-read -cf - -T /tmp/new | tar -C /backups/uploads -xf -

# Перевірка: копія відновлюється повністю, у ній є компанії, а всі фото на місці.
dropdb --if-exists --force "$check" 2>/dev/null
createdb "$check"
pg_restore --exit-on-error --no-owner --no-privileges -d "$check" /backups/db/unfinished.partial
query() { psql -X -v ON_ERROR_STOP=1 -d "$check" -Atc "$1"; }
companies="$(query 'select count(*) from companies')"
[ "$companies" -gt 0 ] || { echo "У копії бази немає жодної компанії."; exit 1; }
query 'select storage_key from files' | sort > /tmp/expected
(cd /backups/uploads && find . -type f -printf '%P\n' | sort) > /tmp/have
missing="$(comm -23 /tmp/expected /tmp/have | wc -l)"

mv /backups/db/unfinished.partial "$dump"
echo "компаній $companies, фото $(wc -l < /tmp/have), бракує фото $missing" > "$dump.txt"
(cd /backups/db && sha256sum "$stamp.dump" > "$stamp.dump.sha256")
date -Is > /backups/last-success

# Прибираються лише старі знімки бази; щойно зроблений свіжий, тому лишається завжди.
find /backups/db -maxdepth 1 -type f -name '20*.dump*' -mtime "+${BACKUP_KEEP_DAYS:-14}" -delete

echo "Копія $stamp готова й перевірена: $(cat "$dump.txt"), база $(du -h "$dump" | cut -f1)."
[ "$missing" -eq 0 ] || echo "УВАГА: $missing фото згадано в базі, але їхніх файлів немає і в самій системі."
