#!/usr/bin/env bash
set -euo pipefail
umask 077
operation=${1:-}
case "$operation" in preflight|deploy|verify) ;; *) exit 2 ;; esac
: "${PREVIEW_NAMESPACE:?}" "${PREVIEW_AKS_ID:?}" "${PREVIEW_BINDING_SHA256:?}" "${PREVIEW_DATABASE_ID:?}"
: "${PREVIEW_REGISTRY:?}" "${PREVIEW_API_DIGEST:?}" "${PREVIEW_WEB_DIGEST:?}" "${PREVIEW_IMAGE_PUBLIC_KEY:?}"
: "${PREVIEW_CLIENT_ID:?}" "${PREVIEW_TENANT_ID:?}" "${PREVIEW_VAULT:?}" "${PREVIEW_ARTIFACT_ACCOUNT:?}"
: "${PREVIEW_INGRESS_CLASS:?}" "${PREVIEW_WEB_HOST:?}" "${PREVIEW_API_HOST:?}" "${PREVIEW_TLS_SECRET:?}"
[[ $PREVIEW_NAMESPACE =~ ^marketplace-preview-[a-z0-9]([-a-z0-9]*[a-z0-9])?$ && ${#PREVIEW_NAMESPACE} -le 50 ]]
[[ $PREVIEW_AKS_ID =~ ^/subscriptions/([a-fA-F0-9-]{36})/resourceGroups/([A-Za-z0-9_.()-]+)/providers/Microsoft.ContainerService/managedClusters/([A-Za-z0-9_-]+)$ ]]
aks_subscription=${BASH_REMATCH[1]} aks_group=${BASH_REMATCH[2]} aks_name=${BASH_REMATCH[3]}
[[ $PREVIEW_DATABASE_ID =~ ^/subscriptions/[a-fA-F0-9-]{36}/resourceGroups/[A-Za-z0-9_.()-]+/providers/Microsoft.DBforPostgreSQL/flexibleServers/[a-z0-9-]+/databases/[a-z0-9_]+$ ]]
[[ $PREVIEW_REGISTRY =~ ^[a-z0-9]+\.azurecr\.io$ && $PREVIEW_ARTIFACT_ACCOUNT =~ ^[a-z0-9]{3,24}$ ]]
[[ $PREVIEW_API_DIGEST =~ ^sha256:[0-9a-f]{64}$ && $PREVIEW_WEB_DIGEST =~ ^sha256:[0-9a-f]{64}$ ]]
[[ $PREVIEW_CLIENT_ID =~ ^[a-fA-F0-9-]{36}$ && $PREVIEW_TENANT_ID =~ ^[a-fA-F0-9-]{36}$ ]]
for value in "$PREVIEW_VAULT" "$PREVIEW_WEB_HOST" "$PREVIEW_API_HOST" "$PREVIEW_TLS_SECRET" "$PREVIEW_INGRESS_CLASS"; do
    [[ $value =~ ^[a-z0-9]([a-z0-9.-]*[a-z0-9])?$ ]]
done
[[ $PREVIEW_WEB_HOST == *.* && $PREVIEW_API_HOST == *.* && $PREVIEW_WEB_HOST != "$PREVIEW_API_HOST" ]]
binding=$(printf '%s\n' "$PREVIEW_AKS_ID" "$PREVIEW_NAMESPACE" "$PREVIEW_DATABASE_ID" "$PREVIEW_REGISTRY" \
    "$PREVIEW_CLIENT_ID" "$PREVIEW_TENANT_ID" "$PREVIEW_VAULT" "$PREVIEW_ARTIFACT_ACCOUNT" \
    "$PREVIEW_INGRESS_CLASS" "$PREVIEW_WEB_HOST" "$PREVIEW_API_HOST" "$PREVIEW_TLS_SECRET" | sha256sum | cut -d' ' -f1)
[[ $binding == "$PREVIEW_BINDING_SHA256" ]] || { echo 'Preview binding differs from the operator-reviewed target.'; exit 1; }
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
export KUBECONFIG="$work/kubeconfig" DOCKER_CONFIG="$work/docker"
mkdir -m 700 "$DOCKER_CONFIG"
printf '%s\n' "$PREVIEW_IMAGE_PUBLIC_KEY" > "$work/image.pub"
az resource show --ids "$PREVIEW_DATABASE_ID" --query id --output none
az aks get-credentials --subscription "$aks_subscription" --resource-group "$aks_group" --name "$aks_name" --file "$KUBECONFIG" --format exec --output none
kubelogin convert-kubeconfig -l azurecli
kube=(kubectl -n "$PREVIEW_NAMESPACE" --request-timeout=15s)
actual=$("${kube[@]}" get namespace "$PREVIEW_NAMESPACE" -o jsonpath='{.metadata.annotations.engineering-products\.io/preview-binding-sha256}')
[[ $actual == "$binding" ]] || { echo 'Namespace lacks the reviewed preview binding.'; exit 1; }
az acr login --name "${PREVIEW_REGISTRY%.azurecr.io}" --only-show-errors >/dev/null
for image in "api@$PREVIEW_API_DIGEST" "web@$PREVIEW_WEB_DIGEST"; do
    cosign verify --key "$work/image.pub" "$PREVIEW_REGISTRY/marketplace-preview/$image" >/dev/null
done
args=(--namespace "$PREVIEW_NAMESPACE"
      --set-string "registry=$PREVIEW_REGISTRY,digests.api=$PREVIEW_API_DIGEST,digests.web=$PREVIEW_WEB_DIGEST"
      --set-string "api.clientId=$PREVIEW_CLIENT_ID,api.tenantId=$PREVIEW_TENANT_ID,api.vaultName=$PREVIEW_VAULT"
      --set-string "ingress.webHost=$PREVIEW_WEB_HOST,ingress.apiHost=$PREVIEW_API_HOST,ingress.className=$PREVIEW_INGRESS_CLASS,ingress.tlsSecret=$PREVIEW_TLS_SECRET"
      --set preview.enabled=true --set-string "preview.artifactStorageAccount=$PREVIEW_ARTIFACT_ACCOUNT")
case "$operation" in
    preflight)
        helm template marketplace-preview infrastructure/helm/marketplace "${args[@]}" >/dev/null
        for resource in deployments.apps services serviceaccounts ingresses.networking.k8s.io \
            secretproviderclasses.secrets-store.csi.x-k8s.io secrets; do
            for verb in get create patch; do
                "${kube[@]}" auth can-i "$verb" "$resource" --quiet ||
                    { echo "Preview deployment permission missing: $verb $resource"; exit 1; }
            done
        done
        echo 'Read-only preview binding, namespace, database resource, image signatures and chart rendering verified.'
        ;;
    deploy)
        [[ ${PREVIEW_SCHEMA_REVIEWED:-} == true ]] || { echo 'Separately migrated preview schema must be reviewed.'; exit 1; }
        helm upgrade --install marketplace-preview infrastructure/helm/marketplace "${args[@]}" --atomic --timeout 10m
        ;;
    verify)
        for component in api web; do
            "${kube[@]}" rollout status "deployment/marketplace-preview-$component" --timeout=15s
            expected="$PREVIEW_API_DIGEST"
            if [[ $component == web ]]; then expected="$PREVIEW_WEB_DIGEST"; fi
            actual=$("${kube[@]}" get deployment "marketplace-preview-$component" -o jsonpath='{.spec.template.spec.containers[0].image}')
            [[ $actual == "$PREVIEW_REGISTRY/marketplace-preview/$component@$expected" ]] ||
                { echo 'Deployed image differs from the approved preview digest.'; exit 1; }
        done
        curl -fsS --proto '=https' --max-time 15 "https://$PREVIEW_API_HOST/health/ready" >/dev/null
        curl -fsS --proto '=https' --max-time 15 "https://$PREVIEW_WEB_HOST/products" >/dev/null
        echo 'Preview rollout and HTTPS health verified. Authenticated publication and download require separate acceptance.'
        ;;
esac
