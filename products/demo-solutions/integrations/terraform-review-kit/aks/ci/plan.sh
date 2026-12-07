#!/usr/bin/env bash
# Run from the AKS directory with an Azure OIDC session and dedicated backend.
set -euo pipefail
umask 077
target=${1:-}
output=${2:-}
case "$target" in
  development|test|staging|production) ;;
  *) printf '%s\n' 'Invalid deployment profile' >&2; exit 2 ;;
esac
if [[ $output != /* || ! -d $output || -e $output/approved.tfplan || -L $output ]]; then
  printf '%s\n' 'Use a new private absolute plan directory' >&2
  exit 2
fi
: "${BACKEND_CONFIG:?Supply the protected backend config path}"
: "${CONNECTED_NETWORKS:?Supply the reviewed connected-CIDR JSON path}"
profile="environments/$target.tfvars.json"
for name in $(compgen -e); do
  if [[ $name == TF_CLI_ARGS* || $name == TF_LOG* ]]; then unset "$name"; fi
done
python3 check-network.py "$profile" --connected "$CONNECTED_NETWORKS"
terraform init -input=false -lockfile=readonly -backend-config="$BACKEND_CONFIG"
terraform validate -no-color
terraform plan -input=false -lock-timeout=60s -var-file="$profile" -out="$output/approved.tfplan" >"$output/plan.log" 2>&1 ||
  { printf '%s\n' 'Terraform plan failed; inspect the private diagnostics' >&2; exit 1; }
fingerprint=$(shasum -a 256 "$output/approved.tfplan" | cut -d' ' -f1)
kit=$(cd "$(dirname "$0")/../../.." && pwd)
config="$output/review.json"
python3 - "$config" "$output/approved.tfplan" "$fingerprint" <<'PY'
import json
from pathlib import Path
import sys
Path(sys.argv[1]).write_text(json.dumps({
    "savedPlan": sys.argv[2], "expectedSha256": sys.argv[3],
    "directory": str(Path.cwd()), "limits": {"delete": 0, "replace": 0},
}))
PY
python3 "$kit/operate.py" "$config"
printf '%s\n' "$fingerprint" > "$output/plan.sha256"
git rev-parse HEAD > "$output/commit.sha"
