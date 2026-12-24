#!/bin/bash
# Щодня о BACKUP_TIME робить копію. Пропущену (сервер був вимкнений) робить одразу, невдалу повторює за годину.
set -uo pipefail

time="${BACKUP_TIME:-02:30}"
date -d "today $time" >/dev/null || { echo "BACKUP_TIME має бути у вигляді ГГ:ХХ"; exit 1; }

copy() {
  until bash /scripts/backup.sh; do
    echo "$(date -Is) Копія НЕ вдалася, повтор за годину."
    sleep 3600
  done
}

# Під час першого запуску таблиці з'являються лише тоді, коли API застосує міграції.
until psql -X -Atc 'select 1 from companies limit 1' 2>/dev/null | grep -q 1; do sleep 10; done

[ -n "$(find /backups/last-success -mmin -1440 2>/dev/null)" ] || copy

while true; do
  next="$(date -d "today $time" +%s)"
  [ "$next" -gt "$(date +%s)" ] || next="$(date -d "tomorrow $time" +%s)"
  echo "$(date -Is) Наступна копія: $(date -d "@$next" '+%Y-%m-%d %H:%M')."
  # Короткими кроками: довгий sleep збивається, коли машина засинає.
  while [ "$(date +%s)" -lt "$next" ]; do sleep 30; done
  copy
done
