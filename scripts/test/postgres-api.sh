#!/usr/bin/env bash
set -euo pipefail
umask 077

cd "$(dirname "$0")/../.."
pg_bin="${POSTGRES_BIN:-$(pg_config --bindir)}"
work="$(mktemp -d)"
pg_running=false
cleanup() {
  if [[ "$pg_running" == true ]]; then
    "$pg_bin/pg_ctl" -D "$work/data" -m fast -w stop >/dev/null || return
  fi
  rm -rf -- "$work"
}
trap cleanup EXIT

port="$(python3 - <<'PYTHON'
import socket
with socket.socket() as sock:
    sock.bind(("127.0.0.1", 0))
    print(sock.getsockname()[1])
PYTHON
)"
password="$(python3 -c 'import secrets; print(secrets.token_hex(24))')"
printf '%s\n' "$password" > "$work/password"
"$pg_bin/initdb" -D "$work/data" --auth-local=trust --auth-host=scram-sha-256 \
  --pwfile="$work/password" --username=marketplace_test --no-locale --encoding=UTF8 >/dev/null
rm -- "$work/password"
"$pg_bin/pg_ctl" -D "$work/data" -l "$work/postgres.log" \
  -o "-h 127.0.0.1 -p $port -k $work" -w start >/dev/null
pg_running=true
"$pg_bin/createdb" -h "$work" -p "$port" -U marketplace_test marketplace_test

# Never inherit a connection string for migration or tests.
export ConnectionStrings__Postgres="Host=127.0.0.1;Port=$port;Database=marketplace_test;Username=marketplace_test;Password=$password;SSL Mode=Disable"
unset password
export Database__IamAuthentication=false
api=services/api/EngineeringProducts.Api
tests=services/api/EngineeringProducts.Api.Tests/EngineeringProducts.Api.Tests.csproj
dotnet build "$tests" --nologo
dotnet "$api/bin/Debug/net10.0/EngineeringProducts.Api.dll" --migrate-database
dotnet test "$tests" --no-build --nologo "$@"
