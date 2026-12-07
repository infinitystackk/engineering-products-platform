#!/usr/bin/env bash
set -euo pipefail
if [[ $# != 4 || $1 != --disposable || $2 != kind-epp-acceptance* || ! $3 =~ @sha256:[a-f0-9]{64}$ || ! $4 =~ @sha256:[a-f0-9]{64}$ || $3 == "$4" ]]; then
  echo 'Usage: disposable-acceptance.sh --disposable kind-epp-acceptance… HEALTHY_DIGEST_REF FAILING_DIGEST_REF' >&2
  exit 2
fi
: "${KUBECONFIG:?Use an explicitly isolated kubeconfig for the disposable kind cluster}"
context=$2
namespace="epp-acceptance-$(python3 -c 'import secrets; print(secrets.token_hex(8))')"
root=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rmdir "$work" 2>/dev/null || true' EXIT
kubectl --context "$context" create namespace "$namespace"
cleanup() {
  kubectl --context "$context" delete namespace "$namespace" --wait=false
  rmdir "$work"
}
trap cleanup EXIT
helm_args=(--kube-context "$context" --namespace "$namespace")
kubectl_args=(--context "$context" --namespace "$namespace")
helm template sample "$root/chart" --namespace "$namespace" -f "$root/profiles/test.yaml" --set-string "image=$3" |
  kubectl "${kubectl_args[@]}" apply --dry-run=server --validate=strict -f -
helm install sample "$root/chart" "${helm_args[@]}" -f "$root/profiles/test.yaml" --set-string "image=$3" --wait --timeout 120s
kubectl "${kubectl_args[@]}" rollout status deployment/sample --timeout=90s
helm upgrade sample "$root/chart" "${helm_args[@]}" -f "$root/profiles/test.yaml" --set-string "image=$4"
if kubectl "${kubectl_args[@]}" rollout status deployment/sample --timeout=35s; then
  echo 'Negative rollout unexpectedly passed' >&2
  exit 1
fi
helm rollback sample 1 "${helm_args[@]}" --wait --timeout 120s
kubectl "${kubectl_args[@]}" rollout status deployment/sample --timeout=90s
[[ $(kubectl "${kubectl_args[@]}" get deployment sample -o=jsonpath='{.spec.template.spec.containers[0].image}') == "$3" ]]
