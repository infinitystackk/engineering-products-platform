#!/usr/bin/env bash
set -euo pipefail

command -v kind >/dev/null || { echo "kind is required." >&2; exit 1; }
command -v kubectl >/dev/null || { echo "kubectl is required." >&2; exit 1; }

cluster_name="engineering-platform"
if ! kind get clusters | grep -Fxq "$cluster_name"; then
  kind create cluster --name "$cluster_name" --config deploy/kubernetes/kind-demo.yaml
else
  echo "kind cluster '$cluster_name' already exists; leaving it unchanged."
fi

kubectl --context "kind-$cluster_name" apply -f deploy/kubernetes/engineering-platform-readonly-rbac.yaml

echo
echo "Kubernetes API endpoint: https://127.0.0.1:6443"
echo "Allowed host configuration: KUBERNETES__ALLOWEDHOSTS__0=127.0.0.1"
echo
echo "Short-lived read-only service-account token (valid for one hour):"
kubectl --context "kind-$cluster_name" -n engineering-platform-system create token engineering-platform-reader --duration=1h
echo
echo "Trust the cluster CA in the trust store used by the API process before connecting."
echo "Register the endpoint and token in the Kubernetes Management workspace."
