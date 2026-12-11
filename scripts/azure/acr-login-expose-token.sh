#!/usr/bin/env bash
set -euo pipefail
umask 077

login_server="${1:?ACR login server required}"
[[ "$login_server" =~ ^[a-z0-9]+\.azurecr\.io$ ]]
: "${DOCKER_CONFIG:?isolated Docker credential directory required}"
mkdir -p "$DOCKER_CONFIG"

response="$(az acr login --name "${login_server%.azurecr.io}" --expose-token \
  --only-show-errors --output json)"
reported_server="$(jq -er '.loginServer' <<< "$response")"
token="$(jq -er '.accessToken' <<< "$response")"
[[ "$reported_server" == "$login_server" && -n "$token" ]]
auth="$(printf '00000000-0000-0000-0000-000000000000:%s' "$token" | base64 | tr -d '\r\n')"
jq -n --arg server "$login_server" --arg auth "$auth" \
  '{auths: {($server): {auth: $auth}}}' > "$DOCKER_CONFIG/config.json"
chmod 600 "$DOCKER_CONFIG/config.json"
unset response token auth
