#!/usr/bin/env bash
set -euo pipefail

origin="$(bash scripts/azure/terraform-stack.sh release output -raw web_origin)"
[[ "$origin" == https://* ]] || exit 1

for attempt in {1..40}; do
  # Wake both HTTP workloads before checking ready revisions.
  curl --silent --max-time 15 --output /dev/null "$origin/api/platform/status" || true
  ready=true
  for app in api web; do
    digest="$(jq -er --arg app "$app" '.[$app] | select(test("^sha256:[a-f0-9]{64}$"))' <<< "$TF_VAR_image_digests")"
    if ! az containerapp show --name "$TF_VAR_name_prefix-$app" --resource-group "$TF_VAR_resource_group" \
      --only-show-errors --output json |
      jq -e --arg app "$app" --arg image "/marketplace/$app@$digest" '
        .properties as $p |
        ($p.latestRevisionName | type == "string" and length > 0) and
        ($p.latestRevisionName == $p.latestReadyRevisionName) and
        any($p.template.containers[]; .name == $app and (.image | endswith($image)))
      ' >/dev/null; then
      ready=false
    fi
  done
  if [[ "$ready" == true ]]; then
    exec bash scripts/azure/smoke.sh "$origin"
  fi
  sleep 10
done
echo "The intended API and web revisions did not become ready." >&2
exit 1
