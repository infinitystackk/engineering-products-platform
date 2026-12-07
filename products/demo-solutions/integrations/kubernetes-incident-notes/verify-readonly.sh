#!/usr/bin/env bash
set -euo pipefail
if [[ $# != 2 || $1 != --disposable ]]; then
  echo 'Usage: verify-readonly.sh --disposable DIAGNOSTICS_CONFIG_JSON' >&2
  exit 2
fi
: "${KUBECONFIG:?Use an explicitly isolated kubeconfig}"
root=$(cd "$(dirname "$0")/.." && pwd)
python3 - "$2" <<'PY'
import json,sys,subprocess
from pathlib import Path
config = json.loads(Path(sys.argv[1]).read_text())
context = config["context"]
if not context.startswith("kind-epp-acceptance"):
    sys.exit("Use the dedicated acceptance cluster")
base = [config.get("kubectl","kubectl"), "--context", context,
        "--namespace", config["namespace"], "--request-timeout=10s", "auth", "can-i"]
for permission, expected in [(["get","pods"], "yes"), (["get","secrets"], "no"),
                             (["delete","deployments"], "no")]:
    result = subprocess.run([*base, *permission], capture_output=True, text=True, timeout=15)
    if result.stdout.strip() != expected or result.returncode != (0 if expected == "yes" else 1):
        sys.exit("Unexpected diagnostics permission boundary")
PY
python3 "$root/operate.py" "$2"
