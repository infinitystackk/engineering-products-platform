#!/usr/bin/env bash
set -euo pipefail
umask 077
if [[ $# != 2 || $1 != /* || ! $2 =~ ^[a-f0-9]{64}$ ]]; then
  printf '%s\n' 'Supply the absolute artifact directory and approved SHA-256' >&2
  exit 2
fi
: "${BACKEND_CONFIG:?Supply protected backend configuration}"
artifact=$1
fingerprint=$2
if [[ $fingerprint != "$(cat "$artifact/plan.sha256")" ||
      "$(git rev-parse HEAD)" != "$(cat "$artifact/commit.sha")" ]]; then
  printf '%s\n' 'Artifact metadata differs from the reviewed plan or checkout' >&2
  exit 2
fi
for name in $(compgen -e); do
  if [[ $name == TF_CLI_ARGS* || $name == TF_LOG* ]]; then unset "$name"; fi
done
terraform init -input=false -lockfile=readonly -backend-config="$BACKEND_CONFIG"
export APPROVED_COMMIT="$(git rev-parse HEAD)"
bash "$(dirname "$0")/review-apply.sh" --execute-reviewed-plan "$artifact/approved.tfplan" "$fingerprint"
