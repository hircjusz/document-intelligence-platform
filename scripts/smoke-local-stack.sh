#!/usr/bin/env bash
# Smoke test for the local Docker Compose stack (docker-compose.yml).
# Waits for each service and checks that SQL Server has Full-Text Search,
# Azurite answers on the Blob port and the Service Bus emulator is healthy.
# Usage, from the repository root after `docker compose up -d`:
#   ./scripts/smoke-local-stack.sh
set -euo pipefail

cd "$(dirname "$0")/.."
if [[ -f .env ]]; then
  set -a; source .env; set +a
fi
AZURITE_BLOB_PORT="${AZURITE_BLOB_PORT:-10000}"
SERVICEBUS_HTTP_PORT="${SERVICEBUS_HTTP_PORT:-5300}"
TIMEOUT_SECONDS="${SMOKE_TIMEOUT_SECONDS:-180}"

wait_for() {
  local name="$1"; shift
  local deadline=$((SECONDS + TIMEOUT_SECONDS))
  until "$@" >/dev/null 2>&1; do
    if (( SECONDS >= deadline )); then
      echo "FAIL  $name: not ready after ${TIMEOUT_SECONDS}s" >&2
      return 1
    fi
    sleep 3
  done
}

sql() {
  docker compose exec -T sqlserver /opt/mssql-tools18/bin/sqlcmd \
    -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -b -h -1 -W -Q "SET NOCOUNT ON; $1"
}

wait_for "SQL Server" sql "SELECT 1"
fts="$(sql "SELECT SERVERPROPERTY('IsFullTextInstalled')" | tr -d '[:space:]')"
if [[ "$fts" != "1" ]]; then
  echo "FAIL  SQL Server: IsFullTextInstalled = '$fts', expected 1" >&2
  exit 1
fi
echo "OK    SQL Server: Full-Text Search installed"

# Azurite answers an anonymous request with an HTTP status (403); any response means it is up.
wait_for "Azurite" curl -s -o /dev/null "http://127.0.0.1:${AZURITE_BLOB_PORT}/devstoreaccount1?comp=list"
echo "OK    Azurite: Blob endpoint on port ${AZURITE_BLOB_PORT}"

wait_for "Service Bus emulator" curl -fs "http://127.0.0.1:${SERVICEBUS_HTTP_PORT}/health"
echo "OK    Service Bus emulator: healthy on port ${SERVICEBUS_HTTP_PORT}"

echo "Local stack is ready."
