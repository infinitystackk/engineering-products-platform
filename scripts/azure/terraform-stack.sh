#!/usr/bin/env bash
set -euo pipefail

stack="${1:?stack required}"
operation="${2:?operation required}"
case "$stack" in foundation|migration|release) ;; *) exit 2 ;; esac
case "$operation" in plan|apply|output) ;; *) exit 2 ;; esac
shift 2
dir="infrastructure/terraform/azure/$stack"
tf=(terraform "-chdir=$dir")

"${tf[@]}" init -input=false -no-color -lockfile=readonly \
  "-backend-config=storage_account_name=$AZURE_STATE_ACCOUNT" \
  "-backend-config=container_name=$AZURE_STATE_CONTAINER" \
  "-backend-config=key=$stack.tfstate" >&2

case "$operation" in
  plan)
    "${tf[@]}" plan -input=false -no-color -lock-timeout=120s
    ;;
  apply)
    umask 077
    plan="$(mktemp "$RUNNER_TEMP/$stack.XXXXXXXX")"
    trap 'rm -f "$plan"' EXIT
    "${tf[@]}" plan -input=false -no-color -lock-timeout=120s -out="$plan"
    # Avoid accidental deletes/replacements of production resources on routine deployment.
    "${tf[@]}" show -json "$plan" |
      jq -e 'all(.resource_changes[]?; (.change.actions | index("delete")) == null)' >/dev/null
    "${tf[@]}" apply -input=false -no-color -lock-timeout=120s "$plan"
    ;;
  output)
    "${tf[@]}" output -no-color "$@"
    ;;
esac
