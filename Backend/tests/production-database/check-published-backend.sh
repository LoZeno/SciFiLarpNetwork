#!/usr/bin/env bash
# Does what an operator does with a published backend (SPEC-80): prepares PostgreSQL with the script, applies the schema as
# the maintenance user, and starts the backend as the runtime user.
# Usage: check-published-backend.sh <folder with both published programs>, with a superuser "postgres" on localhost:5432.
set -euo pipefail

backend=$1
repository=$(cd "$(dirname "$0")/../../.." && pwd)
address=http://127.0.0.1:5080
database='Host=localhost;Port=5432;Database=scifilarpnetwork'
export PGPASSWORD=postgres
# The special characters show that any password works.
export SCIFILARP_MAINTENANCE_PASSWORD="maintenance'\";a=b" SCIFILARP_RUNTIME_PASSWORD="runtime'\";a=b"

# As the operator's guide does it.
quoted() {
  printf '"%s"' "$(printf '%s' "$1" | sed 's/"/""/g')"
}

prepare_database() {
  psql -h localhost -U postgres -d postgres "$@" -f "$repository/deployment/Database/prepare-database.sql"
}

# Without a terminal, psql reads the passwords from its input.
prepare_with_prompts() {
  env "$@" setsid --wait \
    psql -h localhost -U postgres -d postgres -v database=asked -v maintenance_user="asked Maintenance" \
    -v runtime_user="asked Runtime" -f "$repository/deployment/Database/prepare-database.sql"
}

start_backend() {
  exec env ConnectionStrings__EventStore="$database;Username=scifilarp_runtime;Password=$(quoted "$SCIFILARP_RUNTIME_PASSWORD")" \
    "$backend/SciFiLarpNetwork.Backend" --urls "$address"
}

prepare_database
prepare_database
# Names that SQL must quote.
prepare_database -v database="Other Game" -v maintenance_user="Other Maintenance" -v runtime_user="Other Runtime"

not_given=(-u SCIFILARP_MAINTENANCE_PASSWORD -u SCIFILARP_RUNTIME_PASSWORD)
empty=(SCIFILARP_MAINTENANCE_PASSWORD= SCIFILARP_RUNTIME_PASSWORD=)
if printf 'one\nanother\n' | prepare_with_prompts "${not_given[@]}"; then
  echo "The script must stop when the two entries of a password differ."
  exit 1
fi
printf 'one\none\ntwo\ntwo\n' | prepare_with_prompts "${not_given[@]}"
prepare_with_prompts "${empty[@]}" < /dev/null
without_password=$(psql -h localhost -U postgres -d postgres -At \
  -c "SELECT rolname FROM pg_authid WHERE rolname LIKE 'asked%' AND rolpassword IS NULL")
if [[ -n "$without_password" ]]; then
  echo "The script must ask again after a mistyped password, and ignore an empty one. Without a password: $without_password"
  exit 1
fi

psql -h localhost -U postgres -d postgres -v ON_ERROR_STOP=1 -q -c "CREATE ROLE reused_owner" -c "CREATE ROLE reused_group CREATEDB CREATEROLE" \
  -c "CREATE ROLE reused_login LOGIN" -c "GRANT reused_owner TO reused_group" -c "GRANT reused_group TO reused_login"
if output=$(prepare_database -v database=reused -v maintenance_user=reused_owner -v runtime_user=reused_login 2>&1) \
  || ! grep -q "must not be a member of another role" <<< "$output"; then
  echo "The script must refuse a runtime user that is a member of another role. It said: $output"
  exit 1
fi
psql -h localhost -U postgres -d postgres -v ON_ERROR_STOP=1 -q -c "REVOKE reused_owner FROM reused_group"
prepare_database -v database=reused -v maintenance_user=reused_owner -v runtime_user=reused_group
wrong_attributes=$(psql -h localhost -U postgres -d postgres -At \
  -c "SELECT rolname FROM pg_roles WHERE rolname IN ('reused_owner', 'reused_group')
      AND (NOT rolcanlogin OR rolcreatedb OR rolcreaterole)")
if [[ -n "$wrong_attributes" ]]; then
  echo "Both users must be able to log in, and not to make databases or users. Wrong: $wrong_attributes"
  exit 1
fi

# As on a server that was set up without UTF-8.
template_encoding() {
  psql -h localhost -U postgres -d postgres -v ON_ERROR_STOP=1 -q \
    -c "UPDATE pg_database SET encoding = pg_char_to_encoding('$1') WHERE datname IN ('template0', 'template1')"
}
template_encoding SQL_ASCII
prepare_database -v database=accents
psql -h localhost -U postgres -d postgres -v ON_ERROR_STOP=1 -q -c "CREATE DATABASE no_accents ENCODING 'SQL_ASCII' TEMPLATE template1"
template_encoding UTF8
encoding=$(psql -h localhost -U postgres -d accents -At -c "SHOW server_encoding")
if [[ "$encoding" != UTF8 ]]; then
  echo "The script must make a UTF8 database on every server. It made: $encoding"
  exit 1
fi
if output=$(prepare_database -v database=no_accents 2>&1) || ! grep -q "encoding is not UTF8" <<< "$output"; then
  echo "The script must refuse a database that is not UTF8. It said: $output"
  exit 1
fi

if output=$(start_backend 2>&1) || ! grep -q "SciFiLarpNetwork.Database apply" <<< "$output"; then
  echo "The backend must stop at an empty database and name the command to run. It said: $output"
  exit 1
fi

# The settings file as it is published, with the password from the environment, then from the input.
"$backend/SciFiLarpNetwork.Database" apply
printf '%s\n' "$SCIFILARP_MAINTENANCE_PASSWORD" | env -u SCIFILARP_MAINTENANCE_PASSWORD "$backend/SciFiLarpNetwork.Database" check

log=$(mktemp)
ConnectionStrings__EventStore="Host=127.0.0.1;Port=1;Database=none;Username=none" \
  "$backend/SciFiLarpNetwork.Backend" --urls "$address" > "$log" 2>&1 &
waiting=$!
for _ in {1..30}; do
  if grep -q "Trying again" "$log"; then break; fi
  sleep 1
done
kill "$waiting"
if ! wait "$waiting" || ! grep -q "Trying again" "$log"; then
  echo "A backend that waits for PostgreSQL must end normally when it is stopped. It said: $(cat "$log")"
  exit 1
fi

start_backend &
server=$!
trap 'kill "$server" 2> /dev/null || true' EXIT
curl --fail --silent --show-error --retry 30 --retry-delay 1 --retry-connrefused --retry-all-errors "$address/health/ready"
echo
"$backend/SciFiLarpNetwork.Database" parked
echo "The published backend works with the two production users."
