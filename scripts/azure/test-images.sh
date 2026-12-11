#!/usr/bin/env bash
set -euo pipefail

api_image="${API_IMAGE_REF:-marketplace/api:build}"
web_image="${WEB_IMAGE_REF:-marketplace/web:build}"
[[ "$api_image" == marketplace/api:build || "$api_image" =~ ^[a-z0-9]+\.azurecr\.io/marketplace/api@sha256:[a-f0-9]{64}$ ]]
[[ "$web_image" == marketplace/web:build || "$web_image" =~ ^[a-z0-9]+\.azurecr\.io/marketplace/web@sha256:[a-f0-9]{64}$ ]]

cleanup() {
  docker rm -f azure-test-web azure-test-unconfigured azure-test-api azure-test-postgres >/dev/null 2>&1 || true
  docker network rm azure-image-tests >/dev/null 2>&1 || true
}
trap cleanup EXIT
docker network create azure-image-tests
docker run -d --name azure-test-postgres --network azure-image-tests --network-alias postgres \
  -e POSTGRES_DB=marketplace -e POSTGRES_PASSWORD=disposable-ci-only postgres:16-alpine
for attempt in {1..30}; do
  if docker exec azure-test-postgres pg_isready -U postgres -d marketplace -h 127.0.0.1; then break; fi
  sleep 2
done
docker exec -i azure-test-postgres psql -U postgres -d marketplace < scripts/azure/database-roles.sql
docker exec azure-test-postgres psql -v ON_ERROR_STOP=1 -U postgres -d marketplace -c \
  "ALTER ROLE marketplace_migrator PASSWORD 'disposable-ci-only'; ALTER ROLE marketplace_api PASSWORD 'disposable-ci-only';"
export ConnectionStrings__Postgres='Host=postgres;Database=marketplace;Username=marketplace_migrator;Password=disposable-ci-only'

# Validate the exact deployable API image on an empty database and on a retry.
for attempt in 1 2; do
  docker run --rm --network azure-image-tests -e ConnectionStrings__Postgres "$api_image" --migrate-database
done
# Rehearse a logical backup and restore in a separate disposable database.
docker exec azure-test-postgres pg_dump -U postgres -Fc -d marketplace -f /tmp/marketplace-fixture.dump
docker exec azure-test-postgres createdb -U postgres marketplace_restore
docker exec azure-test-postgres pg_restore --exit-on-error -U postgres \
  -d marketplace_restore /tmp/marketplace-fixture.dump
migration_query='SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY "MigrationId"'
original="$(docker exec azure-test-postgres psql -v ON_ERROR_STOP=1 -U postgres -d marketplace -tAc "$migration_query")"
restored="$(docker exec azure-test-postgres psql -v ON_ERROR_STOP=1 -U postgres -d marketplace_restore -tAc "$migration_query")"
[[ -n "$original" && "$original" == "$restored" ]]
export ConnectionStrings__Postgres='Host=postgres;Database=marketplace;Username=marketplace_api;Password=disposable-ci-only'
docker run -d --name azure-test-api --network azure-image-tests --network-alias api \
  -e ConnectionStrings__Postgres \
  -e Authentication__Jwt__SigningKey="$(openssl rand -hex 32)" "$api_image"
docker run -d --name azure-test-web --network azure-image-tests -p 127.0.0.1:3100:3000 \
  -e PLATFORM_API_URL=http://api:8080 "$web_image"
bash scripts/azure/smoke.sh http://127.0.0.1:3100

docker run -d --name azure-test-unconfigured --network azure-image-tests -p 127.0.0.1:3101:3000 "$web_image"
# A published Docker port can briefly reset connections before Node is ready.
for attempt in {1..15}; do
  if status="$(curl --silent --show-error --max-time 3 \
    --output /dev/null --write-out '%{http_code}' http://127.0.0.1:3101/api/platform/status)"; then
    if [[ "$status" == 503 ]]; then
      echo 'Unconfigured storefront returned the expected HTTP 503.'
      exit 0
    fi
    echo "Unconfigured storefront returned HTTP $status; expected HTTP 503." >&2
    exit 1
  fi
  if [[ "$(docker inspect --format '{{.State.Running}}' azure-test-unconfigured)" != true ]]; then
    echo 'Unconfigured storefront container exited before the status check.' >&2
    exit 1
  fi
  sleep 1
done
echo 'Unconfigured storefront did not respond before the startup deadline.' >&2
exit 1
