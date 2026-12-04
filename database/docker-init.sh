#!/bin/sh
# Runs every SQL script in order (GROUP1 .. GROUP12) against the "db" service. Idempotent scripts are safe to repeat.
set -e
SQLCMD=/opt/mssql-tools18/bin/sqlcmd

echo "Waiting for SQL Server..."
until "$SQLCMD" -C -S db -U sa -P "$MSSQL_SA_PASSWORD" -Q "SELECT 1" >/dev/null 2>&1; do sleep 2; done

if "$SQLCMD" -C -S db -U sa -P "$MSSQL_SA_PASSWORD" -h -1 -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM nuvanta.sys.tables WHERE name='Companies'" 2>/dev/null | grep -q "^ *1"; then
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
