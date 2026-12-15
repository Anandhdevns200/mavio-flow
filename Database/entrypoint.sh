#!/bin/bash
set -euo pipefail
if [[ "${ProductEphemeralPostgres:-false}" != "true" ]]; then
  exec dotnet API.dll
fi

# The demo database listens only on a private Unix socket owned by the app user.
export PGDATA="$(mktemp -d /tmp/inventory-db.XXXXXX)"
socket="$(mktemp -d /tmp/inventory-socket.XXXXXX)"
pgbin="$(find /usr/lib/postgresql -name pg_ctl -type f | sort -V | tail -n1)"
pgbin="${pgbin%/*}"
"$pgbin/initdb" -D "$PGDATA" -U app --encoding=UTF8 --locale=C --auth-local=trust --auth-host=reject >/dev/null
"$pgbin/pg_ctl" -D "$PGDATA" -o "-c listen_addresses='' -c unix_socket_directories=$socket -c shared_buffers=24MB -c max_connections=24" -w start
"$pgbin/createdb" -h "$socket" -U app inventory
export ConnectionStrings__Product="Host=$socket;Database=inventory;Username=app;Maximum Pool Size=12"
dotnet API.dll &
api_pid=$!
shutdown() {
  kill -TERM "$api_pid" 2>/dev/null || true
  wait "$api_pid" 2>/dev/null || true
  "$pgbin/pg_ctl" -D "$PGDATA" -m fast -w stop
}
trap 'shutdown; exit 0' TERM INT
status=0
wait "$api_pid" || status=$?
shutdown
exit "$status"
