#!/usr/bin/env bash
set -euo pipefail

origin="$(bash scripts/azure/terraform-stack.sh release output -raw web_origin)"
[[ "$origin" =~ ^https://[a-z0-9.-]+\.azurecontainerapps\.io$ ]] || exit 1

for attempt in {1..40}; do
  # Wake both HTTP workloads before checking ready revisions.
  curl --silent --max-time 15 --output /dev/null "$origin/api/platform/status" || true
  ready=true
  revisions=()
  for app in api web; do
    digest="$(jq -er --arg app "$app" '.[$app] | select(test("^sha256:[a-f0-9]{64}$"))' <<< "$TF_VAR_image_digests")"
    if revision="$(az containerapp show --name "$TF_VAR_name_prefix-$app" --resource-group "$TF_VAR_resource_group" \
      --only-show-errors --output json |
      jq -er --arg app "$app" --arg image "/marketplace/$app@$digest" '
        .properties as $p |
        select($p.latestRevisionName == $p.latestReadyRevisionName and
          any($p.template.containers[]; .name == $app and (.image | endswith($image)))) |
        $p.latestReadyRevisionName | select(type == "string" and test("^[A-Za-z0-9-]+$"))
      ')"; then
      revisions+=("$revision")
    else
      ready=false
    fi
  done
  if [[ "$ready" == true ]]; then
    bash scripts/azure/smoke.sh "$origin"
    for index in 0 1; do
      app=api
      [[ "$index" == 0 ]] || app=web
      revision="${revisions[$index]}"
      replicas="$(az containerapp replica list --name "$TF_VAR_name_prefix-$app" --resource-group "$TF_VAR_resource_group" \
        --revision "$revision" --only-show-errors --query 'length(@)' --output tsv)"
      [[ "$replicas" =~ ^[0-9]+$ ]]
      printf -- '- %s ready revision `%s` · %s replicas observed after smoke check.\n' "$app" "$revision" "$replicas"
    done | tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"
    printf 'Storefront %s and API/database/catalogue smoke %s/api/platform/status passed.\n' "$origin" "$origin" |
      tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"
    exit 0
  fi
  sleep 10
done
echo "The intended API and web revisions did not become ready." >&2
exit 1
