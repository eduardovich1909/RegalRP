#!/usr/bin/env bash
# Explicit Stage86B additive schema deployment, after prior receipt migrations.
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?Set REGAL_DB_HOST}"
: "${REGAL_DB_PORT:?Set REGAL_DB_PORT}"
: "${REGAL_DB_USER:?Set REGAL_DB_USER}"
: "${REGAL_DB_NAME:?Set REGAL_DB_NAME}"
if ! [[ "$REGAL_DB_PORT" =~ ^[0-9]+$ ]] || (( REGAL_DB_PORT<=0 || REGAL_DB_PORT>65535 )); then exit 2; fi
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" --database="$REGAL_DB_NAME")
prior=$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME IN ('virtual_catalog_receipts','pet_purchase_receipts','appearance_purchase_receipts')")
test "$prior" = 3
mariadb "${args[@]}" < database/migrations/20261229_virtual_serial.sql
count=$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='virtual_catalog_receipts' AND COLUMN_NAME IN ('serial','serial_before','serial_after','serial_exists')")
test "$count" = 4
idx=$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='virtual_catalog_receipts' AND INDEX_NAME='uq_virtual_serial' AND NON_UNIQUE=0 AND COLUMN_NAME='serial'")
test "$idx" = 1
itemidx=$(mariadb "${args[@]}" --batch --skip-column-names -e "SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='items_data' AND INDEX_NAME='idx_virtual_item_data' AND COLUMN_NAME='item_data'")
test "$itemidx" = 1
echo "Virtual serial receipt schema ready."
