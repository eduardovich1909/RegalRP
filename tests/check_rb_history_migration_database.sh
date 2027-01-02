#!/usr/bin/env bash
set -Eeuo pipefail
cd "$(dirname "$0")/.."
: "${REGAL_DB_HOST:?}" "${REGAL_DB_PORT:=3306}" "${REGAL_DB_USER:?}" "${REGAL_TEST_DB_NAME:?}"
[[ "$REGAL_TEST_DB_NAME" == regal_test ]] || { echo 'Disposable CI DB only' >&2; exit 1; }
export REGAL_DB_NAME="$REGAL_TEST_DB_NAME" REGAL_DB_PORT
args=(--protocol=tcp -h "$REGAL_DB_HOST" -P "$REGAL_DB_PORT" -u "$REGAL_DB_USER" --database="$REGAL_TEST_DB_NAME" --default-character-set=utf8mb4 --batch --skip-column-names)
# Test uses real main schema and fixture-only accounts, never production.
fixture="INSERT INTO accounts(login,email,password,hwid,ip,socialclub,redbucks,viplvl,vipdate,promocodes,bonuscodes,character1,character2,character3) VALUES"
mariadb "${args[@]}" -e "$fixture ('rb_history_preexisting','rbp@invalid.test','dummy','','','',500,0,NOW(),'[]','[]',1,-1,-2);"
bash scripts/apply-rb-history-migration.sh
bash scripts/apply-rb-history-migration.sh
[[ $(mariadb "${args[@]}" -e "SELECT COUNT(*) FROM regal_rb_history WHERE login='rb_history_preexisting'") == 0 ]]
mariadb "${args[@]}" -e "$fixture ('rb_history_other','rbo@invalid.test','dummy','','','',50,0,NOW(),'[]','[]',2,-1,-2);"
mariadb "${args[@]}" -e "START TRANSACTION; UPDATE accounts SET redbucks=600 WHERE login='rb_history_preexisting'; ROLLBACK; UPDATE accounts SET redbucks=650 WHERE login='rb_history_preexisting'; UPDATE accounts SET redbucks=650 WHERE login='rb_history_preexisting'; UPDATE accounts SET redbucks=400 WHERE login='rb_history_preexisting';"
[[ $(mariadb "${args[@]}" -e "SELECT GROUP_CONCAT(delta ORDER BY id) FROM regal_rb_history WHERE login='rb_history_preexisting'") == '150,-250' ]]
[[ $(mariadb "${args[@]}" -e "SELECT GROUP_CONCAT(delta ORDER BY id) FROM regal_rb_history WHERE login='rb_history_other'") == '50' ]]
[[ $(mariadb "${args[@]}" -e "SELECT redbucks FROM accounts WHERE login='rb_history_preexisting'") == 400 ]]
# A deleted login must never disclose its old ledger to a recreated account.
mariadb "${args[@]}" -e "DELETE FROM accounts WHERE login='rb_history_other'; $fixture ('rb_history_other','rbnew@invalid.test','dummy','','','',0,0,NOW(),'[]','[]',2,-1,-2);"
[[ $(mariadb "${args[@]}" -e "SELECT COUNT(*) FROM regal_rb_history WHERE login='rb_history_other'") == 0 ]]
mariadb "${args[@]}" -e "DELETE FROM accounts WHERE login IN ('rb_history_preexisting','rb_history_other');"
echo 'PASS actual RB signed capture, rollback, idempotent migration, no-op replay, actor isolation and deleted account lifetime'
