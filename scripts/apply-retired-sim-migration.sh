#!/usr/bin/env bash
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?Set REGAL_DB_HOST}"
: "${REGAL_DB_PORT:?Set REGAL_DB_PORT}"
: "${REGAL_DB_USER:?Set REGAL_DB_USER}"
: "${REGAL_DB_NAME:?Set REGAL_DB_NAME}"
[[ "$REGAL_DB_PORT" =~ ^[0-9]+$ ]] && ((REGAL_DB_PORT>=1&&REGAL_DB_PORT<=65535))
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" --database="$REGAL_DB_NAME")
mariadb "${args[@]}" < database/migrations/20270102_retired_sim_numbers.sql
test "$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='retired_sim_numbers' AND COLUMN_NAME IN ('number','former_uuid','retired_at')")" = 3
test "$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='retired_sim_numbers' AND INDEX_NAME='PRIMARY' AND COLUMN_NAME='number' AND NON_UNIQUE=0")" = 1
echo "Retired SIM number schema ready."
