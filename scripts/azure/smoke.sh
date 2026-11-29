#!/usr/bin/env bash
set -euo pipefail

origin="${1:?web origin required}"
for attempt in {1..30}; do
  if body="$(curl --silent --show-error --fail --max-time 12 "$origin/api/platform/status")" &&
    jq -e '.live.status == "available" and .ready.status == "available" and
      .catalogue.status == "available" and (.publishedProductCount | type == "number")' <<< "$body" >/dev/null &&
    page="$(curl --silent --show-error --fail --max-time 12 "$origin/catalogue")" &&
    [[ "$page" == *'<main data-catalogue-state="ready"'* ]]; then
    exit 0
  fi
  sleep 5
done
echo "Storefront, API readiness, or catalogue smoke check failed." >&2
exit 1
