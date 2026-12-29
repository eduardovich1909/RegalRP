#!/usr/bin/env bash
# Explicit deployment step. Run only against the intended REGAL database,
# after backup and the prior Stage75A schema. No dump or record export.
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?Set REGAL_DB_HOST for the intended database}"
: "${REGAL_DB_PORT:?Set REGAL_DB_PORT}"
: "${REGAL_DB_USER:?Set REGAL_DB_USER}"
: "${REGAL_DB_NAME:?Set REGAL_DB_NAME}"
[[ "$REGAL_DB_PORT" =~ ^[0-9]+$ ]] && (( REGAL_DB_PORT > 0 && REGAL_DB_PORT <= 65535 ))
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" "$REGAL_DB_NAME")
# Set MYSQL_PWD in the invoking environment using the deployment's secret store
# when required. Never print it or pass it as a command-line argument.
mariadb "${args[@]}" < database/migrations/20261229_personal_showroom.sql
# Schema-only confirmation, without returning any application records.
count=$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='personal_showroom_receipts'")
test "$count" = 1
echo "Personal showroom receipt schema ready."
