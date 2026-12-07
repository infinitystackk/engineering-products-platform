#!/usr/bin/env bash
# Run on a protected, approved deployment executor after backend initialization.
set -euo pipefail
umask 077
if [[ $# != 3 || ${1:-} != "--execute-reviewed-plan" ]]; then
  printf '%s\n' 'Usage: review-apply.sh --execute-reviewed-plan ABSOLUTE_PLAN SHA256' >&2
  exit 2
fi
plan=$2
fingerprint=$3
if [[ $plan != /* || ! -f $plan || -L $plan || ! $fingerprint =~ ^[0-9a-f]{64}$ ]]; then
  printf '%s\n' 'Invalid saved-plan path or approved fingerprint' >&2
  exit 2
fi
if [[ ${APPROVED_COMMIT:-} != "$(git rev-parse HEAD)" || -n "$(git status --porcelain --untracked-files=all)" ]]; then
  printf '%s\n' 'Checkout is dirty or differs from the approved commit' >&2
  exit 2
fi
for name in $(compgen -e); do
  if [[ $name == TF_CLI_ARGS* || $name == TF_LOG* ]]; then unset "$name"; fi
done
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
cp -- "$plan" "$work/approved.tfplan"
config="$work/review.json"
python3 - "$config" "$work/approved.tfplan" "$fingerprint" <<'PY'
import json
from pathlib import Path
import sys
Path(sys.argv[1]).write_text(json.dumps({
    "savedPlan": sys.argv[2], "expectedSha256": sys.argv[3],
    "directory": str(Path.cwd()), "limits": {"delete": 0, "replace": 0},
}))
PY
kit=$(cd "$(dirname "$0")/../../.." && pwd)
python3 "$kit/operate.py" "$config"
terraform apply -input=false -lock-timeout=60s "$work/approved.tfplan"
