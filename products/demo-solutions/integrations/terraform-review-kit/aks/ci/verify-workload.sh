#!/usr/bin/env bash
set -euo pipefail
if [[ $# != 4 || $1 != --disposable || ! $3 =~ ^[a-z0-9][-a-z0-9]*$ || ! $4 =~ ^[a-z0-9][-a-z0-9]*$ ]]; then
  echo 'Usage: verify-workload.sh --disposable CONTEXT NAMESPACE DEPLOYMENT' >&2
  exit 2
fi
: "${KUBECONFIG:?Use a dedicated kubeconfig for the reviewed sandbox cluster}"
base=(kubectl --context "$2" --namespace "$3" --request-timeout=100s)
"${base[@]}" rollout status "deployment/$4" --timeout=90s
"${base[@]}" get deployment "$4" -o json | python3 -c 'import json, sys
d = json.load(sys.stdin)
status = d["status"]
expected = d["spec"].get("replicas", 1)
if expected < 1 or status.get("observedGeneration") != d["metadata"]["generation"] or status.get("availableReplicas") != expected:
    raise SystemExit("Workload rollout is incomplete")
images = [c["image"] for c in d["spec"]["template"]["spec"]["containers"]]
import re
if not images or not all(re.search(r"@sha256:[0-9a-f]{64}$", image) for image in images):
    raise SystemExit("Workload images must be digest pinned")
print(json.dumps({"available": expected, "imageDigests": [i.rsplit("@", 1)[1] for i in images]}))'
