#!/usr/bin/env bash
set -Eeuo pipefail
# Explicit CI-only disposable database; never run against a live server.
[[ "${REGAL_TEST_DB_NAME:-}" == regal_test ]] || { echo "Refusing non-test DB"; exit 1; }
db=(mariadb -h "${REGAL_DB_HOST:-127.0.0.1}" -P "${REGAL_DB_PORT:-3306}" -u "${REGAL_DB_USER:-regal_test}" "$REGAL_TEST_DB_NAME" --batch --skip-column-names)
legacy=$("${db[@]}" -e "INSERT INTO questions(Author,Question,Opened,Status) VALUES ('Fixture_Legacy','CI legacy question',NOW(),0); SELECT LAST_INSERT_ID();")
[[ "$legacy" =~ ^[1-9][0-9]*$ ]]
"${db[@]}" < database/migrations/20270102_report_author_uuid.sql
"${db[@]}" < database/migrations/20270102_report_author_uuid.sql
[[ "$("${db[@]}" -e "SELECT COUNT(*) FROM questions WHERE ID=$legacy AND AuthorUuid IS NULL AND Question='CI legacy question'")" == 1 ]]
new=$("${db[@]}" -e "INSERT INTO questions(Author,AuthorUuid,Question,Opened,Status) VALUES ('Fixture_New',1234,'CI new question',NOW(),0); SELECT LAST_INSERT_ID();")
[[ "$new" =~ ^[1-9][0-9]*$ ]]
[[ "$("${db[@]}" -e "UPDATE questions SET Status=1,Response='first' WHERE ID=$new AND Status=0 AND AuthorUuid=1234;SELECT ROW_COUNT();UPDATE questions SET Status=1,Response='second' WHERE ID=$new AND Status=0 AND AuthorUuid=1234;SELECT ROW_COUNT();")" == $'1\n0' ]]
[[ "$("${db[@]}" -e "SELECT Response FROM questions WHERE ID=$new")" == first ]]
"${db[@]}" -e "DELETE FROM questions WHERE ID IN ($legacy,$new)"
echo "PASS legacy row remains unattributed, repeat migration, atomic status CAS only once"
