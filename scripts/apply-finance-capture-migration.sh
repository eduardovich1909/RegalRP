#!/usr/bin/env bash
# Additive capture schema. Must be installed before deploying the writer.
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?Set REGAL_DB_HOST}"
: "${REGAL_DB_PORT:?Set REGAL_DB_PORT}"
: "${REGAL_DB_USER:?Set REGAL_DB_USER}"
: "${REGAL_DB_NAME:?Set REGAL_DB_NAME}"
if ! [[ "$REGAL_DB_PORT" =~ ^[0-9]+$ ]] || (( REGAL_DB_PORT<=0 || REGAL_DB_PORT>65535 )); then exit 2; fi
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" --database="$REGAL_DB_NAME")
mariadb "${args[@]}" < database/migrations/20270101_finance_capture.sql
ready=$(mariadb "${args[@]}" --batch --skip-column-names < database/migrations/20270101_finance_capture_verify.sql)
if [[ "$ready" != 1 ]]; then
    echo "Finance capture schema missing or incompatible; no ALTER or DROP performed." >&2
    exit 1
fi
echo "Partial financial capture schema verified."
