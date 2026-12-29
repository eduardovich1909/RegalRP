#!/usr/bin/env bash
# Explicit Stage78 additive schema deployment, after prior receipt migrations.
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?Set REGAL_DB_HOST}"
: "${REGAL_DB_PORT:?Set REGAL_DB_PORT}"
: "${REGAL_DB_USER:?Set REGAL_DB_USER}"
: "${REGAL_DB_NAME:?Set REGAL_DB_NAME}"
if ! [[ "$REGAL_DB_PORT" =~ ^[0-9]+$ ]] || (( REGAL_DB_PORT<=0 || REGAL_DB_PORT>65535 )); then exit 2; fi
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" --database="$REGAL_DB_NAME")
prior=$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME IN ('organization_leader_receipts','organization_option_receipts','organization_fleet_receipts')")
test "$prior" = 3
mariadb "${args[@]}" < database/migrations/20261229_vehicle_tuning.sql
count=$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='vehicle_tuning_receipts'")
test "$count" = 1
echo "Vehicle tuning receipt schema ready."
