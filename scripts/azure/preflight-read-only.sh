#!/usr/bin/env bash
set -euo pipefail

: "${CLIENT_ID:?Set the existing Entra application client ID locally}"
: "${TENANT_ID:?Set the tenant ID locally}"
: "${SUBSCRIPTION_ID:?Set the subscription ID locally}"
group=engineerings-product-platform-rg
account=tfstaterk
container=tfstate
location=centralindia

az account show --subscription "$SUBSCRIPTION_ID" --output json |
  jq -e --arg sub "$SUBSCRIPTION_ID" --arg tenant "$TENANT_ID" \
    '.id == $sub and .tenantId == $tenant' >/dev/null

group_id="$(az group show --subscription "$SUBSCRIPTION_ID" --name "$group" --query id --output tsv)"
printf 'Deployment resource group: %s\n' "$group_id"
az resource list --subscription "$SUBSCRIPTION_ID" --resource-group "$group" \
  --query '[].{name:name,type:type,region:location,id:id}' --output table
principal="$(az ad sp show --id "$CLIENT_ID" --query id --output tsv)"
az ad app federated-credential list --id "$CLIENT_ID" \
  --query '[].{name:name,issuer:issuer,subject:subject,audiences:audiences}' --output json
az role assignment list --subscription "$SUBSCRIPTION_ID" --assignee-object-id "$principal" \
  --scope "$group_id" --include-inherited --all --output json

az storage account show --subscription "$SUBSCRIPTION_ID" --resource-group "$group" --name "$account" \
  --query '{sku:sku.name,region:primaryLocation,tls:minimumTlsVersion,https:enableHttpsTrafficOnly,sharedKey:allowSharedKeyAccess,publicBlob:allowBlobPublicAccess,publicNetwork:publicNetworkAccess,networkRules:networkRuleSet,encryption:encryption}' --output json
az storage account blob-service-properties show --subscription "$SUBSCRIPTION_ID" \
  --resource-group "$group" --account-name "$account" \
  --query '{versioning:isVersioningEnabled,blobDelete:deleteRetentionPolicy,containerDelete:containerDeleteRetentionPolicy}' --output json
exists="$(az storage container exists --account-name "$account" --name "$container" \
  --auth-mode login --query exists --output tsv)"
case "$exists" in
  true) echo "Production state container exists. Review its inventory below." ;;
  false) echo "Production state container is absent. Review Terraform bootstrap creation." ;;
  *) echo "Production state container existence was not confirmed." >&2; exit 1 ;;
esac
if [[ "$exists" == true ]]; then
  az storage container show --account-name "$account" --name "$container" --auth-mode login \
    --query '{name:name,publicAccess:properties.publicAccess}' --output json
  az role assignment list --subscription "$SUBSCRIPTION_ID" --assignee-object-id "$principal" \
    --scope "$group_id/providers/Microsoft.Storage/storageAccounts/$account/blobServices/default/containers/$container" \
    --include-inherited --all --output json
  # Azure CLI follows list pagination. State contents are never printed.
  for include in v s d; do
    az storage blob list --account-name "$account" --container-name "$container" \
      --auth-mode login --num-results "*" --include "$include" \
      --query '[].{key:name,version:versionId,current:isCurrentVersion,snapshot:snapshot,deleted:deleted,lease:properties.lease,etag:properties.etag}' --output json
  done
fi

az postgres flexible-server list-skus --subscription "$SUBSCRIPTION_ID" --location "$location" --output table
az provider show --subscription "$SUBSCRIPTION_ID" --namespace Microsoft.App \
  --query "resourceTypes[?resourceType=='managedEnvironments'].{resourceType:resourceType,locations:locations}" --output json
for namespace in Microsoft.App Microsoft.ContainerRegistry Microsoft.DBforPostgreSQL Microsoft.Consumption Microsoft.Insights Microsoft.KeyVault Microsoft.ManagedIdentity Microsoft.Network Microsoft.OperationalInsights Microsoft.Storage; do
  az provider show --subscription "$SUBSCRIPTION_ID" --namespace "$namespace" \
    --query '{namespace:namespace,registration:registrationState}' --output json
done
