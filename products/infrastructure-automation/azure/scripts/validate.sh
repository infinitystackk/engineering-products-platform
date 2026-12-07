#!/usr/bin/env bash
set -euo pipefail
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
workspace=$(mktemp -d)
trap 'rm -rf -- "$workspace"' EXIT
terraform fmt -check -recursive "$repo/azure"
for root in "$repo/azure/bootstrap" "$repo"/azure/stacks/*; do
    [[ -f $root/.terraform.lock.hcl ]] || { echo "Missing reviewed provider lock: $root" >&2; exit 1; }
    export TF_DATA_DIR="$workspace/$(basename "$root")"
    terraform -chdir="$root" init -backend=false -input=false -lockfile=readonly
    terraform -chdir="$root" validate -no-color
    if compgen -G "$root/tests/*.tftest.hcl" >/dev/null; then
        terraform -chdir="$root" test -no-color
    fi
done
trivy config --severity HIGH,CRITICAL --exit-code 1 "$repo/azure"
python3 -m unittest discover -s "$repo/azure/scripts" -p 'test_*.py'
