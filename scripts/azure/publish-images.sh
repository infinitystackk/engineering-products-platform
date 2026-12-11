#!/usr/bin/env bash
set -euo pipefail

operation="${1:?operation required}"
registry_name="${TF_VAR_name_prefix}acr"
registry="$(az acr show --name "$registry_name" --resource-group "$TF_VAR_resource_group" \
  --query loginServer --output tsv --only-show-errors)"
[[ "$registry" =~ ^[a-z0-9]+(-[a-z0-9]+)*\.azurecr\.io$ ]]

verify_signature() {
  local reference="$1" source_commit="$2"
  shift 2
  cosign verify \
    --certificate-identity "https://github.com/$GITHUB_REPOSITORY/.github/workflows/azure-production-deploy.yml@refs/heads/main" \
    --certificate-oidc-issuer https://token.actions.githubusercontent.com \
    -a "source_sha=$source_commit" "$@" "$reference" >/dev/null
}

case "$operation" in
  push)
    cd "${2:?artifact directory required}"
    printf '%s\n' "$GITHUB_SHA" | cmp - source-sha
    [[ "$EXPECTED_ARCHIVE_SHA256" =~ ^[a-f0-9]{64}$ ]] || exit 1
    printf '%s  images.tar\n' "$EXPECTED_ARCHIVE_SHA256" | shasum -a 256 --strict --check
    shasum -a 256 --strict --check images.sha256
    for image in api web; do
      jq -e '.bomFormat == "CycloneDX" and (.components | type == "array")' "$image.cdx.json" >/dev/null
    done
    network_policy="$(az acr show --name "$registry_name" --resource-group "$TF_VAR_resource_group" \
      --query '{publicNetworkAccess:publicNetworkAccess,defaultAction:networkRuleSet.defaultAction}' \
      --output json --only-show-errors)"
    jq -e '(.publicNetworkAccess == null or .publicNetworkAccess == "Enabled") and
      (.defaultAction == null or .defaultAction == "Allow")' <<< "$network_policy" >/dev/null || {
      echo 'GitHub-hosted publication requires the existing ACR public endpoint to allow the runner.' >&2
      exit 1
    }
    docker load --input images.tar
    az acr login --name "$registry_name" --only-show-errors
    build_tag="build-$GITHUB_SHA-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT"
    for image in api web; do
      local_id="$(docker image inspect --format '{{.Id}}' "marketplace/$image:build")"
      [[ "$(docker image inspect --format '{{index .Config.Labels "org.opencontainers.image.revision"}}' "marketplace/$image:build")" == "$GITHUB_SHA" ]]
      target="$registry/marketplace/$image:$build_tag"
      docker tag "marketplace/$image:build" "$target"
      docker push "$target"
      digest="$(az acr repository show --name "$registry_name" --image "marketplace/$image:$build_tag" \
        --query digest --output tsv --only-show-errors)"
      [[ "$digest" =~ ^sha256:[a-f0-9]{64}$ ]]
      docker pull "$registry/marketplace/$image@$digest"
      [[ "$(docker image inspect --format '{{.Id}}' "$registry/marketplace/$image@$digest")" == "$local_id" ]]
      reference="$registry/marketplace/$image@$digest"
      cosign sign --yes -a "source_sha=$GITHUB_SHA" -a "source_run=$GITHUB_RUN_ID" "$reference"
      verify_signature "$reference" "$GITHUB_SHA" -a "source_run=$GITHUB_RUN_ID"
      printf '%s=%s\n' "$image" "$digest" >> "$GITHUB_OUTPUT"
      printf '%s_ref=%s\n' "$image" "$reference" >> "$GITHUB_OUTPUT"
      printf -- '- Candidate `%s` · `%s`\n' "$target" "$digest" >> "$GITHUB_STEP_SUMMARY"
    done
    ;;
  candidate)
    run="${2:?candidate publication run required}"
    [[ "$run" =~ ^[0-9]+$ ]]
    tag="build-$GITHUB_SHA-$run-1"
    bash scripts/azure/acr-login-expose-token.sh "$registry"
    verified=()
    for image in api web; do
      digest="$(az acr repository show --name "$registry_name" --image "marketplace/$image:$tag" \
        --query digest --output tsv --only-show-errors)"
      [[ "$digest" =~ ^sha256:[a-f0-9]{64}$ ]]
      verify_signature "$registry/marketplace/$image@$digest" "$GITHUB_SHA" -a "source_run=$run"
      verified+=("$image=$digest")
    done
    printf '%s\n' "${verified[@]}" >> "$GITHUB_OUTPUT"
    ;;
  migration-plan-candidate|aks-launch-candidate)
    run="${2:?candidate publication run required}"
    case "$operation:${PUBLISH_OPERATION:-}" in
      migration-plan-candidate:plan-migration) candidate=scripts/azure/migration-plan-candidate.json ;;
      aks-launch-candidate:verify-aks-images|aks-launch-candidate:migrate-aks|aks-launch-candidate:deploy-aks)
        candidate=scripts/azure/aks-launch-candidate.json ;;
      *) exit 2 ;;
    esac
    source_sha="$(jq -er --arg run "$run" 'select(.run == $run) | .commit | select(test("^[0-9a-f]{40}$"))' "$candidate")"
    bash scripts/azure/acr-login-expose-token.sh "$registry"
    verified=()
    for image in api web; do
      digest="$(jq -er --arg image "$image" '.[$image] | select(test("^sha256:[0-9a-f]{64}$"))' "$candidate")"
      verify_signature "$registry/marketplace/$image@$digest" "$source_sha" -a "source_run=$run"
      verified+=("$image=$digest")
    done
    printf '%s\n' "${verified[@]}" >> "$GITHUB_OUTPUT"
    ;;
  record)
    az acr login --name "$registry_name" --only-show-errors
    tag="released-$GITHUB_SHA-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT"
    for image in api web; do
      jq -er --arg image "$image" '.[$image] | select(test("^sha256:[a-f0-9]{64}$"))' <<< "$TF_VAR_image_digests" |
        { read -r digest
          source="$registry/marketplace/$image@$digest"
          verify_signature "$source" "$GITHUB_SHA"
          target="$registry/marketplace/$image:$tag"
          docker pull "$source"
          docker tag "$source" "$target"
          docker push "$target"
          [[ "$(az acr repository show --name "$registry_name" --image "marketplace/$image:$tag" \
            --query digest --output tsv --only-show-errors)" == "$digest" ]]
        }
    done
    {
      printf 'Known-good rollback tag: `%s`\n\n' "$tag"
      jq -r 'to_entries[] | "- \(.key) `\(.value)`"' <<< "$TF_VAR_image_digests"
    } >> "$GITHUB_STEP_SUMMARY"
    ;;
  resolve)
    tag="${2:?release tag required}"
    [[ "$tag" =~ ^released-([a-f0-9]{40})-([0-9]+)-1$ ]] || exit 1
    source_sha="${BASH_REMATCH[1]}"
    source_run="${BASH_REMATCH[2]}"
    : "${GH_TOKEN:?GitHub Actions read access unavailable}"
    curl --fail --silent --show-error --max-time 15 \
      --header "Authorization: Bearer $GH_TOKEN" --header 'Accept: application/vnd.github+json' \
      "$GITHUB_API_URL/repos/$GITHUB_REPOSITORY/actions/runs/$source_run" |
      jq -e --arg sha "$source_sha" '
        .conclusion == "success" and .head_sha == $sha and .head_branch == "main" and
        .event == "workflow_dispatch" and .path == ".github/workflows/azure-production-deploy.yml"
        and ((.display_title // "") |
          ((startswith("Azure app ") | not) or test("^Azure app apply-release candidate [0-9]+$")))
      ' >/dev/null
    az acr login --name "$registry_name" --only-show-errors
    for image in api web; do
      digest="$(az acr repository show --name "$registry_name" --image "marketplace/$image:$tag" \
        --query digest --output tsv --only-show-errors)"
      [[ "$digest" =~ ^sha256:[a-f0-9]{64}$ ]]
      verify_signature "$registry/marketplace/$image@$digest" "$source_sha"
      printf '%s=%s\n' "$image" "$digest" >> "$GITHUB_OUTPUT"
    done
    ;;
  *) exit 2 ;;
esac
