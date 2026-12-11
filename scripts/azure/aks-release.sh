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

artifact_storage_account() {
  local expected="${TF_VAR_name_prefix}artifacts"
  [[ "$expected" =~ ^[a-z0-9]{3,24}$ ]] || return 1
  az storage account show -g "$TF_VAR_resource_group" -n "$expected" --only-show-errors -o json |
    jq -er --arg expected "$expected" '
      select(.name == $expected and .publicNetworkAccess == "Disabled"
        and .allowBlobPublicAccess == false and .allowSharedKeyAccess == false)
      | .name'
}

verify_ingress_prerequisites() {
  [[ "$AKS_WEB_HOST" != "$AKS_API_HOST" ]] || {
    echo 'The marketplace web and API hostnames must be distinct.' >&2
    return 1
  }
  local input
  for input in "$AKS_WEB_HOST" "$AKS_API_HOST" "$AKS_INGRESS_CLASS" "$AKS_TLS_SECRET"; do
    [[ "$input" =~ ^[a-z0-9]([a-z0-9.-]*[a-z0-9])?$ ]] || {
      echo 'Expected approved marketplace host, ingress class, and TLS secret names.' >&2
      return 1
    }
  done
  "${kube[@]}" get ingressclass "$AKS_INGRESS_CLASS" -o name >/dev/null || return 1
  "${kube[@]}" get secret "$AKS_TLS_SECRET" -o jsonpath='{.data.tls\.crt}' |
    openssl base64 -d -A |
    bash scripts/azure/check-aks-ingress-certificate.sh "$AKS_WEB_HOST" "$AKS_API_HOST"
}

case "$PUBLISH_OPERATION" in
  verify-aks-runner)
    dns_private() {
      python3 - "$1" <<'PYTHON'
import ipaddress
import socket
import sys
ranges = [ipaddress.ip_network(cidr) for cidr in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16")]
addresses = {ipaddress.ip_address(result[4][0]) for result in socket.getaddrinfo(sys.argv[1], None)}
if not addresses or any(not any(ip in network for network in ranges) for ip in addresses):
    sys.exit("Expected DNS to resolve only to private addresses")
PYTHON
    }
    dns_private "$private_fqdn"
    registry="$(az acr show --name "${TF_VAR_name_prefix}acr" -g "$TF_VAR_resource_group" \
      --query loginServer --only-show-errors -o tsv)"
    [[ "$registry" =~ ^[a-z0-9]+\.azurecr\.io$ ]]
    [[ "$(curl --silent --show-error --max-time 10 --output /dev/null --write-out '%{http_code}' \
      "https://$registry/v2/")" == 401 ]]
    for workload in api migration; do
      host="$TF_VAR_name_prefix-$workload-kv.vault.azure.net"
      dns_private "$host"
      [[ "$(curl --silent --show-error --max-time 10 --output /dev/null --write-out '%{http_code}' \
        "https://$host/secrets?api-version=7.4")" == 401 ]]
    done
    postgres="$(az postgres flexible-server show -g "$TF_VAR_resource_group" \
      -n "$TF_VAR_name_prefix-pg" --query fullyQualifiedDomainName -o tsv --only-show-errors)"
    [[ "$postgres" =~ ^[a-z0-9.-]+\.postgres\.database\.azure\.com$ ]]
    dns_private "$postgres"
    python3 - "$postgres" <<'PYTHON'
import subprocess
import sys

host = sys.argv[1]
try:
    result = subprocess.run(
        ["openssl", "s_client", "-starttls", "postgres", "-connect", f"{host}:5432",
         "-servername", host, "-verify_hostname", host, "-verify_return_error", "-brief"],
        input=b"", stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=12, check=False,
    )
except subprocess.TimeoutExpired:
    sys.exit("PostgreSQL TLS verification timed out")
if result.returncode != 0:
    sys.exit("PostgreSQL TLS verification failed")
PYTHON
    storage="$(artifact_storage_account)"
    host="$storage.blob.core.windows.net"
    dns_private "$host"
    case "$(curl --silent --show-error --max-time 10 --output /dev/null --write-out '%{http_code}' \
      "https://$host/?comp=list")" in
      401|403) ;;
      *) echo 'Private artifact storage did not reject an anonymous request.' >&2; exit 1 ;;
    esac
    echo 'Private AKS API, Entra namespace access, ACR HTTPS, private Key Vault and Blob HTTPS, and PostgreSQL TLS verified from the runner.'
    exit 0 ;;
  configure-aks-tls)
    [[ "$AKS_WEB_HOST" != "$AKS_API_HOST" ]]
    for input in "$AKS_WEB_HOST" "$AKS_API_HOST" "$AKS_TLS_SECRET" "$AKS_TLS_CLUSTER_ISSUER"; do
      [[ "$input" =~ ^[a-z0-9]([a-z0-9.-]*[a-z0-9])?$ ]]
    done
    "${kube[@]}" get clusterissuer "$AKS_TLS_CLUSTER_ISSUER" -o json | jq -e '
      any(.status.conditions[]?; .type == "Ready" and .status == "True")
      and (.spec.acme.solvers | length > 0)
      and all(.spec.acme.solvers[]; .dns01 != null)
    ' >/dev/null
    jq -n --arg secret "$AKS_TLS_SECRET" --arg issuer "$AKS_TLS_CLUSTER_ISSUER" \
      --arg web "$AKS_WEB_HOST" --arg api "$AKS_API_HOST" '
      {apiVersion:"cert-manager.io/v1", kind:"Certificate", metadata:{name:"marketplace-ingress"},
       spec:{secretName:$secret, issuerRef:{name:$issuer,kind:"ClusterIssuer",group:"cert-manager.io"},
             dnsNames:[$web,$api]}}' |
      "${kube[@]}" apply --server-side --field-manager=epp-ingress-tls -f -
    "${kube[@]}" wait --for=condition=Ready certificate/marketplace-ingress --timeout=10m
    echo 'The approved DNS-01 issuer has provisioned the marketplace TLS certificate.'
    exit 0 ;;
  verify-aks-dns-tls)
    verify_ingress_prerequisites
    expected="$( "${kube[@]}" get ingress marketplace -o json |
      jq -ce '[.status.loadBalancer.ingress[]? | (.ip // .hostname)] | select(length > 0)')"
    for host in "$AKS_WEB_HOST" "$AKS_API_HOST"; do
      python3 - "$host" "$expected" <<'PYTHON'
import json
import socket
import sys

def resolve(host):
    return {result[4][0] for result in socket.getaddrinfo(host, None)}

actual = resolve(sys.argv[1])
approved = set().union(*(resolve(target) for target in json.loads(sys.argv[2])))
if not actual or not actual <= approved:
    sys.exit("Public DNS does not resolve to the marketplace ingress")
PYTHON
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
    metadata="$(az acr manifest show-metadata --registry "${registry%.azurecr.io}" \
      --name "marketplace/${spec%%:*}@${spec#*:}" --only-show-errors --output json)"
    jq -e '.os == "linux" and .architecture == "amd64"' <<< "$metadata" >/dev/null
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
verify_ingress_prerequisites
api_identity="$(identity api)"
artifact_account="$(artifact_storage_account)" || { echo 'Expected an existing private artifact account with Shared Key disabled.' >&2; exit 1; }
helm upgrade --install marketplace infrastructure/helm/marketplace -n "$namespace" \
  --set-string "registry=$registry,digests.api=$api,digests.web=$web" \
  --set-string "api.clientId=$api_identity,api.vaultName=$TF_VAR_name_prefix-api-kv,api.tenantId=$tenant,api.artifactStorageAccount=$artifact_account" \
  --set-string "ingress.className=$AKS_INGRESS_CLASS,ingress.webHost=$AKS_WEB_HOST,ingress.apiHost=$AKS_API_HOST,ingress.tlsSecret=$AKS_TLS_SECRET" \
  --atomic --timeout 10m
