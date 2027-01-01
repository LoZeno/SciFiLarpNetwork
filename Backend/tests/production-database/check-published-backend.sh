#!/usr/bin/env bash
# Does what an operator does with a published backend (SPEC-80): prepares PostgreSQL with the script, applies the schema as
# the maintenance user, and starts the backend as the runtime user.
# Usage: check-published-backend.sh <folder of the published backend>, with a superuser "postgres" on localhost:5432.
set -euo pipefail

backend=$1
repository=$(cd "$(dirname "$0")/../../.." && pwd)
address=http://127.0.0.1:5080
database='Host=localhost;Port=5432;Database=scifilarpnetwork'
export PGPASSWORD=postgres
# The quote shows that the script passes any password on as it is.
export SCIFILARP_MAINTENANCE_PASSWORD="maintenance'local" SCIFILARP_RUNTIME_PASSWORD="runtime'local"

prepare_database() {
  psql -h localhost -U postgres -d postgres "$@" -f "$repository/deployment/Database/prepare-database.sql"
}

start_backend() {
  exec env ConnectionStrings__EventStore="$database;Username=scifilarp_runtime;Password=$SCIFILARP_RUNTIME_PASSWORD" \
    "$backend/SciFiLarpNetwork.Backend" --urls "$address"
}

prepare_database
prepare_database
# Names that SQL must quote.
prepare_database -v database="Other Game" -v maintenance_user="Other Maintenance" -v runtime_user="Other Runtime"

if output=$(start_backend 2>&1) || ! grep -q "db-apply" <<< "$output"; then
  echo "The backend must stop at an empty database and name db-apply. It said: $output"
  exit 1
fi

ConnectionStrings__EventStoreMaintenance="$database;Username=scifilarp_maintenance;Password=$SCIFILARP_MAINTENANCE_PASSWORD" \
  "$backend/SciFiLarpNetwork.Backend" db-apply > /dev/null

start_backend &
server=$!
trap 'kill "$server" 2> /dev/null || true' EXIT
curl --fail --silent --show-error --retry 30 --retry-delay 1 --retry-connrefused --retry-all-errors "$address/health/ready"
echo
echo "The published backend works with the two production users."
