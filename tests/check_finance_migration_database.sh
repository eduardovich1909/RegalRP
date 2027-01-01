#!/usr/bin/env bash
# Disposable schema ONLY, before database/main.sql import.
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?}" "${REGAL_DB_PORT:?}" "${REGAL_DB_USER:?}" "${REGAL_TEST_DB_NAME:?}"
[[ "$REGAL_DB_HOST" == 127.0.0.1 && "$REGAL_DB_USER" == regal_test && "$REGAL_TEST_DB_NAME" == regal_test ]]
export REGAL_DB_NAME="$REGAL_TEST_DB_NAME"
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" --database="$REGAL_DB_NAME" --batch --skip-column-names)
sql(){ mariadb "${args[@]}" -e "$1"; }
# Never touch a preexisting table, even on a test schema.
test "$(sql "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events'")" = 0
created=0
cleanup(){ if [[ "$created" == 1 ]]; then sql "DROP TABLE IF EXISTS regal_finance_events" >/dev/null; fi; }
trap cleanup EXIT
created=1
sql "CREATE TABLE regal_finance_events(actor INT NOT NULL, delta INT NOT NULL) ENGINE=InnoDB; INSERT INTO regal_finance_events VALUES(77,42)"
if bash scripts/apply-finance-capture-migration.sh; then
  echo 'FAIL: malformed existing table was accepted' >&2
  exit 1
fi
test "$(sql 'SELECT actor,delta FROM regal_finance_events')" = $'77\t42'
test "$(sql "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events'")" = 2
sql "DROP TABLE regal_finance_events"
bash scripts/apply-finance-capture-migration.sh
test "$(sql 'SELECT COUNT(*) FROM regal_finance_events')" = 0
sql "INSERT INTO regal_finance_events(actor,source,operation_key,operation_id,delta,occurred_utc) VALUES (78,'battlepass',REPEAT('b',64),'disposable-test',123,UTC_TIMESTAMP(6))"
bash scripts/apply-finance-capture-migration.sh
test "$(sql 'SELECT actor,delta FROM regal_finance_events')" = $'78\t123'
# Missing diagnostic index is incompatible, not an excuse to ALTER a live schema.
sql "ALTER TABLE regal_finance_events DROP INDEX idx_regal_finance_actor_time"
if bash scripts/apply-finance-capture-migration.sh; then
  echo 'FAIL: missing query index was accepted' >&2
  exit 1
fi
test "$(sql 'SELECT actor,delta FROM regal_finance_events')" = $'78\t123'
echo 'PASS: malformed schema refused/preserved, absent schema installed, repeat preserved event, missing index refused'
