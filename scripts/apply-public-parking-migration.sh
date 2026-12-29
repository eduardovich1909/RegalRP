#!/usr/bin/env bash
# Explicit stopped-server migration. Never weaken or guess unknown constraints.
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?Set REGAL_DB_HOST}"
: "${REGAL_DB_PORT:?Set REGAL_DB_PORT}"
: "${REGAL_DB_USER:?Set REGAL_DB_USER}"
: "${REGAL_DB_NAME:?Set REGAL_DB_NAME}"
if ! [[ "$REGAL_DB_PORT" =~ ^[0-9]+$ ]] || (( REGAL_DB_PORT<=0 || REGAL_DB_PORT>65535 )); then exit 2; fi
if [[ -n "${REGAL_DB_PASSWORD:-}" ]]; then export MYSQL_PWD="$REGAL_DB_PASSWORD"; fi
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" --database="$REGAL_DB_NAME")
read_check(){ mariadb "${args[@]}" --batch --skip-column-names -e "SELECT LOWER(REPLACE(REPLACE(CHECK_CLAUSE,' ',''),CHAR(96),'')) FROM information_schema.CHECK_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND TABLE_NAME='vehicle_evac_receipts' AND CONSTRAINT_NAME='$1'"; }
old_dest='destinationin(1,2,3)'
new_dest='destinationin(1,2,3,4)'
old_shape="destination=2anddimension>0andslot>=0andposition_after=''androtation_after=''ordestinationin(1,3)anddimension=0andslot=-1andposition_after<>''androtation_after<>''"
new_shape="${old_shape}ordestination=4andgarage_id=0anddimension=0andslot=-1andposition_after<>''androtation_after<>''"
stored_dest='destinationin(1,2,3,4,5)'
stored_shape="${new_shape}ordestination=5andgarage_id=0anddimension=0andslot=-1andposition_after<>''androtation_after<>''andsource_position=''andnative_health_before=-1anddb_position_before=''anddb_rotation_before=''"
dest=$(read_check destination); shape=$(read_check CONSTRAINT_3)
if [[ "$dest" == "$stored_dest" && "$shape" == "$stored_shape" ]]; then
    echo "Public parking receipt schema ready (stored mode already applied)."
    exit 0
fi
if [[ "$dest" == "$old_dest" && "$shape" == "$old_shape" ]]; then
    mariadb "${args[@]}" < database/migrations/20261229_public_parking.sql
elif [[ "$dest" != "$new_dest" || "$shape" != "$new_shape" ]]; then
    echo "Unexpected evacuation receipt constraints; migration refused." >&2; exit 1
fi
[[ "$(read_check destination)" == "$new_dest" && "$(read_check CONSTRAINT_3)" == "$new_shape" ]]
echo "Public parking receipt schema ready."
