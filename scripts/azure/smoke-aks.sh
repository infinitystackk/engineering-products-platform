#!/usr/bin/env bash
set -euo pipefail

web_origin="${1:?public web HTTPS origin required}"
api_origin="${2:?public API HTTPS origin required}"
slug="${3:?approved published product slug required}"
mode="${4:-marketplace}"
case "$mode" in marketplace|catalogue-preview) ;; *) exit 2 ;; esac
[[ "$slug" =~ ^[a-z0-9]+(-[a-z0-9]+)*$ ]] || {
  echo 'Expected an approved URL-safe product slug.' >&2
  exit 1
}
for origin in "$web_origin" "$api_origin"; do
  [[ "$origin" =~ ^https://[a-z0-9]([a-z0-9.-]*[a-z0-9])?$ ]] || {
    echo 'Expected a bare public HTTPS origin.' >&2
    exit 1
  }
done
[[ "$web_origin" != "$api_origin" ]]
for origin in "$web_origin" "$api_origin"; do
  hostname="${origin#https://}"
  headers="$(curl --silent --show-error --max-time 12 --dump-header - --output /dev/null "http://$hostname/")"
  grep -Eiq '^HTTP/[^ ]+ 308([[:space:]]|$)' <<< "$headers" &&
    grep -Eiq "^location: https://$hostname/([[:space:]]|$)" <<< "$headers" || {
      printf 'Expected HTTP to redirect to the same HTTPS host at %s.\n' "$hostname" >&2
      exit 1
    }
done
if [[ "$mode" == marketplace ]]; then
  for origin in "$web_origin" "$api_origin"; do
    headers="$(curl --silent --show-error --max-time 12 --dump-header - --output /dev/null "$origin/")"
    for expected in \
      '^x-content-type-options: nosniff' \
      '^x-frame-options: DENY' \
      '^referrer-policy: strict-origin-when-cross-origin' \
      '^cross-origin-opener-policy: same-origin-allow-popups' \
      '^x-permitted-cross-domain-policies: none' \
      '^strict-transport-security: max-age=31536000; includeSubDomains'; do
      grep -Eiq "$expected" <<< "$headers" || {
        printf 'Expected production response header matching %s at %s.\n' "$expected" "$origin" >&2
        exit 1
      }
    done
  done
fi
for path in /health/live /health/ready; do
  status="$(curl --silent --show-error --fail --max-time 12 --output /dev/null \
    --write-out '%{http_code}' "$api_origin$path")"
  [[ "$status" == 200 ]]
done
api_auth_status="$(curl --silent --show-error --max-time 12 --output /dev/null \
  --write-out '%{http_code}' "$api_origin/api/identity/me")"
[[ "$api_auth_status" == 401 ]] || {
  printf 'Expected API-host identity route to require authentication; observed HTTP %s.\n' "$api_auth_status" >&2
  exit 1
}
bash "$(dirname "$0")/smoke.sh" "$web_origin"

product="$(curl --silent --show-error --fail --max-time 12 \
  "$api_origin/api/catalogue/products/$slug")"
if ! jq -e --arg slug "$slug" '
  .slug == $slug and
  ([.name, .description, .summary, .category, .version] |
    all(type == "string" and (length > 0))) and
  (.priceMinorUnits | type == "number" and . >= 0 and . == floor) and
  (.currency | test("^[A-Z]{3}$")) and
  (.artifactSha256 | test("^[a-fA-F0-9]{64}$"))
' <<< "$product" >/dev/null; then
  echo 'The approved product did not return complete published catalogue metadata.' >&2
  exit 1
fi
detail="$(curl --silent --show-error --fail --max-time 12 "$web_origin/products/$slug")"
[[ "$detail" == *'class="product-detail"'* ]] || {
  echo 'The storefront did not render the approved product detail.' >&2
  exit 1
}
printf 'Verified published product %s at %s and API readiness at %s/health/ready\n' \
  "$slug" "$web_origin" "$api_origin"

if [[ "$mode" == catalogue-preview ]]; then
  home="$(curl --silent --show-error --fail --max-time 12 "$web_origin/")"
  [[ "$home" == *'class="demo-pill">DEMO<'* ]] || {
    echo 'The public storefront is missing the visible demo label.' >&2
    exit 1
  }
  download_status="$(curl --silent --show-error --max-time 12 --output /dev/null \
    --write-out '%{http_code}' "$web_origin/api/commerce/downloads/$slug")"
  case "$download_status" in
    401|403|404|503) ;;
    *) echo 'The preview download endpoint did not deny anonymous access.' >&2; exit 1 ;;
  esac
  echo 'Catalogue preview verified. Buyer and seller acceptance remains separate.'
  exit 0
fi

# Read-only checks. Never send a registration, purchase, or download request
# with credentials, and do not treat authentication enforcement as proof of a sale.
for path in /api/identity/me /api/commerce/purchases "/api/commerce/downloads/$slug"; do
  status="$(curl --silent --show-error --max-time 12 --output /dev/null \
    --write-out '%{http_code}' "$web_origin$path")"
  case "$status" in
    401) ;;
    503)
      printf 'Production capability unavailable: %s (HTTP 503)\n' "$path" >&2
      exit 1 ;;
    *)
      printf 'Expected an authentication challenge from %s; observed HTTP %s\n' "$path" "$status" >&2
      exit 1 ;;
  esac
done
echo 'Read-only marketplace checks passed. Production checkout and seller flows require separate authenticated acceptance.'
