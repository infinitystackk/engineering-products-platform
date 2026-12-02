#!/usr/bin/env bash
set -euo pipefail
umask 077

cluster="$TF_VAR_name_prefix-aks"
namespace=marketplace
export KUBECONFIG="$AZURE_CONFIG_DIR/aks-kubeconfig"
private_fqdn="$(az aks show -g "$TF_VAR_resource_group" -n "$cluster" \
  --query 'privateFqdn' --only-show-errors -o tsv)"
[[ "$private_fqdn" =~ ^[a-zA-Z0-9][a-zA-Z0-9.-]+$ ]]
az aks get-credentials -g "$TF_VAR_resource_group" -n "$cluster" --file "$KUBECONFIG" \
  --format exec --only-show-errors >/dev/null
[[ "$(kubectl config view --minify -o jsonpath='{.clusters[0].cluster.server}')" == "https://$private_fqdn:443" ||
   "$(kubectl config view --minify -o jsonpath='{.clusters[0].cluster.server}')" == "https://$private_fqdn" ]]
kubelogin convert-kubeconfig -l azurecli
kube=(kubectl --request-timeout=12s --namespace "$namespace")
"${kube[@]}" get services -o name >/dev/null

case "$PUBLISH_OPERATION" in
  verify-aks-runner)
    echo 'Private cluster API, Entra authentication and namespace read access verified.'
    exit 0 ;;
  verify-aks-dns-tls)
    [[ "$AKS_WEB_HOST" != "$AKS_API_HOST" ]]
    "${kube[@]}" get ingressclass "$AKS_INGRESS_CLASS" -o name >/dev/null
    for host in "$AKS_WEB_HOST" "$AKS_API_HOST"; do
      [[ "$host" =~ ^[a-z0-9]([a-z0-9.-]*[a-z0-9])?$ ]]
      "${kube[@]}" get secret "$AKS_TLS_SECRET" -o jsonpath='{.data.tls\.crt}' |
        openssl base64 -d -A |
        openssl x509 -noout -checkend 86400 -checkhost "$host" |
        grep -F 'does match certificate' >/dev/null
      getent ahosts "$host" >/dev/null
    done
    echo 'DNS resolution, ingress class, and certificate names and expiry verified.'
    exit 0 ;;
  verify-aks-images|migrate-aks|deploy-aks) ;;
  *) exit 2 ;;
esac

candidate=scripts/azure/aks-launch-candidate.json
run="$(jq -er .run "$candidate")"
export GITHUB_OUTPUT="$AZURE_CONFIG_DIR/image-digests"
export DOCKER_CONFIG="$AZURE_CONFIG_DIR/docker"
mkdir -p "$DOCKER_CONFIG"
bash scripts/azure/publish-images.sh aks-launch-candidate "$run"
api="$(sed -n 's/^api=//p' "$GITHUB_OUTPUT")"
web="$(sed -n 's/^web=//p' "$GITHUB_OUTPUT")"
registry="$(az acr show --name "${TF_VAR_name_prefix}acr" -g "$TF_VAR_resource_group" \
  --query loginServer --only-show-errors -o tsv)"
[[ "$registry" =~ ^[a-z0-9]+\.azurecr\.io$ ]]
if [[ "$PUBLISH_OPERATION" == verify-aks-images ]]; then
  for spec in "api:$api" "web:$web"; do
    ref="$registry/marketplace/${spec%%:*}@${spec#*:}"
    docker pull --platform linux/amd64 "$ref" >/dev/null
    [[ "$(docker image inspect --format '{{.Os}}/{{.Architecture}}' "$ref")" == linux/amd64 ]]
  done
  echo 'Both verified signed digests are executable as Linux amd64 images.'
  exit 0
fi

tenant="$(az account show --query tenantId -o tsv --only-show-errors)"
identity() {
  az identity show -g "$TF_VAR_resource_group" -n "$TF_VAR_name_prefix-$1" \
    --query clientId -o tsv --only-show-errors
}
migration_release="marketplace-migration-$run"
if [[ "$PUBLISH_OPERATION" == migrate-aks ]]; then
  [[ "${MIGRATION_REVIEWED:-}" == true ]]
  migration_identity="$(identity migration)"
  helm install "$migration_release" infrastructure/helm/marketplace-migration -n "$namespace" \
    --set-string "registry=$registry,apiDigest=$api" \
    --set-string "identity.clientId=$migration_identity,identity.vaultName=$TF_VAR_name_prefix-migration-kv,identity.tenantId=$tenant" \
    --wait --wait-for-jobs --timeout 11m
  echo 'Migration job completed. Helm retains failed jobs for explicit diagnosis.'
  exit 0
fi

"${kube[@]}" get job "$migration_release" -o json | jq -e --arg image "$registry/marketplace/api@$api" '
  any(.status.conditions[]?; .type == "Complete" and .status == "True")
  and .spec.template.spec.containers[0].image == $image
' >/dev/null
[[ "$AKS_WEB_HOST" != "$AKS_API_HOST" ]]
for input in "$AKS_WEB_HOST" "$AKS_API_HOST" "$AKS_INGRESS_CLASS" "$AKS_TLS_SECRET"; do
  [[ "$input" =~ ^[a-z0-9]([a-z0-9.-]*[a-z0-9])?$ ]]
done
api_identity="$(identity api)"
helm upgrade --install marketplace infrastructure/helm/marketplace -n "$namespace" \
  --set-string "registry=$registry,digests.api=$api,digests.web=$web" \
  --set-string "api.clientId=$api_identity,api.vaultName=$TF_VAR_name_prefix-api-kv,api.tenantId=$tenant" \
  --set-string "ingress.className=$AKS_INGRESS_CLASS,ingress.webHost=$AKS_WEB_HOST,ingress.apiHost=$AKS_API_HOST,ingress.tlsSecret=$AKS_TLS_SECRET" \
  --atomic --timeout 10m
