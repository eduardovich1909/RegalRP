#!/usr/bin/env bash
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?Set REGAL_DB_HOST}" "${REGAL_DB_PORT:?Set REGAL_DB_PORT}" "${REGAL_DB_USER:?Set REGAL_DB_USER}" "${REGAL_DB_NAME:?Set REGAL_DB_NAME}"
[[ "$REGAL_DB_PORT" =~ ^[0-9]+$ ]] && ((REGAL_DB_PORT>0 && REGAL_DB_PORT<=65535)) || exit 2
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" --database="$REGAL_DB_NAME" --default-character-set=utf8mb4)
ready=$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.COLUMNS c JOIN information_schema.TABLES t USING(TABLE_SCHEMA,TABLE_NAME) WHERE c.TABLE_SCHEMA=DATABASE() AND c.TABLE_NAME='accounts' AND c.COLUMN_NAME='login' AND c.COLUMN_TYPE='varchar(50)' AND c.COLLATION_NAME='utf8mb4_bin' AND t.ENGINE='InnoDB' AND c.COLUMN_KEY='PRI'")
[[ "$ready" = 1 ]] || { echo 'RB history requires existing InnoDB accounts identity with utf8mb4_bin login; no data changed.' >&2; exit 1; }
mariadb "${args[@]}" < database/migrations/20270102_rb_history.sql
ready=$(mariadb "${args[@]}" --batch --skip-column-names < database/migrations/20270102_rb_history_verify.sql)
[[ "$ready" = 1 ]] || { echo 'RB history schema/triggers incompatible; no existing data dropped.' >&2; exit 1; }
echo 'RB history capture schema verified.'
