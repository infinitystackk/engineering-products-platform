#!/usr/bin/env bash
set -euo pipefail
if [[ $# != 2 || $1 != --disposable ]]; then
  echo 'Usage: verify-live.sh --disposable OPERATOR_CONFIG_JSON' >&2
  exit 2
fi
root=$(cd "$(dirname "$0")/../.." && pwd)
python3 "$root/operate.py" "$2"
work=$(mktemp -d)
trap 'rm -f -- "$work/negative.json"; rmdir "$work"' EXIT
python3 - "$2" "$work/negative.json" <<'PY'
import json, sys
from pathlib import Path
p = json.loads(Path(sys.argv[1]).read_text())
p["expectedRevision"] = ("b" if p["expectedRevision"] == "a" * 40 else "a") * 40
Path(sys.argv[2]).write_text(json.dumps(p))
PY
if report=$(python3 "$root/operate.py" "$work/negative.json"); then
  echo 'Wrong revision was accepted' >&2
  exit 1
fi
printf '%s' "$report" | python3 -c 'import json,sys; assert "Reviewed revision is not synced and healthy" in json.load(sys.stdin)["findings"]'
