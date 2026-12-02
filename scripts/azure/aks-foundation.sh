#!/usr/bin/env bash
set -euo pipefail
umask 077
scratch="$(mktemp -d "$RUNNER_TEMP/aks-foundation.XXXXXXXX")"
trap 'rm -rf -- "$scratch"' EXIT
case "$PUBLISH_OPERATION" in
  plan-aks-foundation) export OPERATION=plan ;;
  apply-aks-foundation)
    [[ "${REVIEWED_PLAN_SHA256:-}" =~ ^[a-f0-9]{64}$ &&
       "${APPROVED_AKS_PLAN_SHA256:-}" == "$REVIEWED_PLAN_SHA256" ]] || {
      echo 'AKS provisioning requires the separately approved foundation fingerprint.'
      exit 1
    }
    export OPERATION=apply ;;
  *) exit 2 ;;
esac
[[ "$AZURE_FOUNDATION_RECOVERY_SHA" == "$GITHUB_SHA" ]]
[[ "${EXPECTED_STATE_LINEAGE:-}" == 823bcc64-360c-83fd-a5ed-08788892e450 &&
   "${EXPECTED_STATE_SERIAL:-}" =~ ^[0-9]+$ ]]
python3 scripts/azure/check-aks-network.py
python3 scripts/azure/verify-foundation-snapshot.py > "$scratch/snapshot.json"
jq -e --arg lineage "$EXPECTED_STATE_LINEAGE" --arg serial "$EXPECTED_STATE_SERIAL" \
  '.lineage == $lineage and (.serial | tostring) == $serial' "$scratch/snapshot.json" >/dev/null
python3 scripts/azure/check-foundation-import-plan.py verify-state \
  "$(jq -er .backup "$scratch/snapshot.json")" \
  infrastructure/terraform/azure/foundation-import-review.tf.txt \
  "/subscriptions/$ARM_SUBSCRIPTION_ID/resourceGroups/$TF_VAR_resource_group"
unset BACKEND_STORAGE_KEY ARM_ACCESS_KEY ARM_SAS_TOKEN
export STACK=foundation AKS_FOUNDATION=true
bash scripts/azure/infrastructure-only.sh
