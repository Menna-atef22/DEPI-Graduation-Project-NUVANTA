#!/bin/sh
# Runs every SQL script in order (GROUP1 .. GROUP19) against the "db" service. Idempotent scripts are safe to repeat.
set -e
SQLCMD=/opt/mssql-tools18/bin/sqlcmd

echo "Waiting for SQL Server..."
until "$SQLCMD" -C -S db -U sa -P "$MSSQL_SA_PASSWORD" -Q "SELECT 1" >/dev/null 2>&1; do sleep 2; done

# Is the nuvanta schema already there? A failed query is NOT the same as "no schema": a restarted SQL Server answers
# SELECT 1 while its databases are still starting (error 904 "cannot be autostarted"), and treating that as "empty" would
# run GROUP1 again and die on CREATE TABLE. So retry until the check itself succeeds, then decide.
echo "Checking the database..."
HAS_SCHEMA=""
for attempt in $(seq 1 90); do
  if out=$("$SQLCMD" -C -S db -U sa -P "$MSSQL_SA_PASSWORD" -h -1 -W -b -Q "SET NOCOUNT ON; IF DB_ID(N'nuvanta') IS NULL SELECT 0 ELSE EXEC(N'SELECT COUNT(*) FROM nuvanta.sys.tables WHERE name = ''Companies''')" 2>/dev/null); then
    HAS_SCHEMA=$(echo "$out" | tr -d '[:space:]')
    break
  fi
  sleep 2
done
if [ -z "$HAS_SCHEMA" ]; then echo "The database never became ready."; exit 1; fi

if [ "$HAS_SCHEMA" = "1" ]; then
  echo "Schema already present: running only the idempotent scripts (GROUP9 onwards)."
  FILES=$(ls /scripts/NUVANTA_GROUP*.sql | sort -V | awk -F'GROUP' '{ split($2, a, "_"); if (a[1] >= 9) print }')
else
  FILES=$(ls /scripts/NUVANTA_GROUP*.sql | sort -V)
fi

for f in $FILES; do
  echo "== $f"
  "$SQLCMD" -C -S db -U sa -P "$MSSQL_SA_PASSWORD" -I -b -i "$f"
done
echo "Database ready."
