#!/usr/bin/env bash
set -euo pipefail

web_origin="${1:?public web HTTPS origin required}"
api_origin="${2:?public API HTTPS origin required}"
for origin in "$web_origin" "$api_origin"; do
  [[ "$origin" =~ ^https://[a-z0-9]([a-z0-9.-]*[a-z0-9])?$ ]] || {
    echo 'Expected a bare public HTTPS origin.' >&2
    exit 1
  }
done
[[ "$web_origin" != "$api_origin" ]]
for path in /health/live /health/ready; do
  status="$(curl --silent --show-error --fail --max-time 12 --output /dev/null \
    --write-out '%{http_code}' "$api_origin$path")"
  [[ "$status" == 200 ]]
done
bash "$(dirname "$0")/smoke.sh" "$web_origin"
printf 'Verified storefront %s and API readiness %s/health/ready\n' "$web_origin" "$api_origin"
