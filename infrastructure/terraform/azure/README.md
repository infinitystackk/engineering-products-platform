# Azure production deployment

> **AKS public application path:** the current AKS launch uses the private API and the ingress in [AKS_INGRESS.md](AKS_INGRESS.md). The Container Apps release instructions below describe the separate legacy ACA path; they do not configure the AKS ingress.

Terraform owns Azure infrastructure and role assignments. GitHub Actions uses Microsoft Entra federation to deploy and run the migration job. Next.js serves the public storefront and proxies browser API calls on the same origin. The ASP.NET API has internal Container Apps ingress, and PostgreSQL uses a delegated private subnet and private DNS.

| Root | Resources and state |
| --- | --- |
| `bootstrap` | Looks up the existing resource group, private state container and Entra service principal. Manages reviewed role assignments using isolated local state. |
| `foundation` | Delegated subnets, private PostgreSQL 16, Container Apps environment, ACR, private Blob containers, two Key Vaults, managed identities, scoped RBAC, Log Analytics and the operations alert group. |
| `migration` | A manual Container Apps job with a migration-only identity, an immutable API image and a Key Vault connection reference. |
| `release` | API and web applications with digest-pinned images, health probes, runtime environment configuration, Key Vault references and restart alerts. |

Production reuses `engineerings-product-platform-rg`, `tfstaterk`, and uses `tfstate` as the production container. Bootstrap uses ARM data sources for the group and private container, and Microsoft Graph to resolve the service principal by the existing application client ID. Terraform references these resources without taking ownership by default. Azure Blob containers cannot be renamed. Preserve the legacy `testate` container and its contents. Azure Blob leases lock the configured state keys. The production roots use `tfstate/foundation.tfstate`, `tfstate/migration.tfstate`, and `tfstate/release.tfstate`. [AzureRM backend authentication and locking](https://developer.hashicorp.com/terraform/language/backend/azurerm)

## Read-only preflight

An authorized operator can inventory the existing resources, role assignments, Entra trust, storage protections, and state metadata using the exact account IDs in a signed-in Azure CLI session.

```sh
# CLIENT_ID, TENANT_ID and SUBSCRIPTION_ID come from the existing approved records.
export CLIENT_ID TENANT_ID SUBSCRIPTION_ID
bash scripts/azure/preflight-read-only.sh
```

The script first confirms whether `tfstate` exists using Entra authentication. An access error is not evidence of absence. Verify the storage account enforces HTTPS and TLS 1.2, disables Shared Key and anonymous access, and uses encryption, blob versioning, blob and container soft delete, and approved retention. Review runner network reachability and record current keys, versions, leases, state ownership and recovery contacts. For any occupied production key, map it to its owning Terraform root and independently compare the saved lineage, serial and resource addresses from a protected snapshot. A key that belongs to another stack blocks the release until a different key or a reconciliation plan is approved. Existing state, storage controls and role assignment ownership require live evidence.

Workloads target Central India regardless of the resource group's metadata location. Verify the approved PostgreSQL SKU from CLI output and subscription quota for PostgreSQL and Azure Container Apps in the Portal. Confirm capacity for two normal replicas and up to six application replicas plus a migration execution, enough subnet addresses for rollout, nonoverlapping CIDRs, globally unique service names, registered providers including `Microsoft.Consumption`, and billing access for resource-group budgets. Namespace registration, quota requests, storage changes and any federation changes need separate authorization. [Container Apps quotas](https://learn.microsoft.com/en-us/azure/container-apps/quotas)

GitHub-hosted runners need HTTPS access to GitHub, Terraform providers, Microsoft Entra, Azure Resource Manager, Blob Storage and ACR. A network-restricted state account needs an approved runner path. Database operators need private routing and DNS to PostgreSQL and TLS hostname verification. The GitHub runner uses the Container Apps migration job instead of connecting to PostgreSQL. Confirm that Container Apps can reach both vaults and ACR accepts ARM-audience Entra tokens. Verify private access using the intended identities before applying.

## GitHub protection and OIDC

Protect remote `main` and create the `production` environment with the single selected branch `main`, independent required reviewers, self-review prevention and administrator bypass disabled. Confirm the GitHub plan supports required reviewers for private repositories. The production gate and rollback lookup use the short-lived job token with `actions: read`. The Azure-authenticated jobs also need `contents: read` and `id-token: write`. Dispatch a fresh run for each attempt. [GitHub environment protection](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments)

For application deployment, confirm the existing Entra application identified by `CLIENT_ID` trusts the GitHub issuer `https://token.actions.githubusercontent.com`, audience `api://AzureADTokenExchange`, and the exact immutable production subject `repo:infinitystackk@359810055/engineering-products-platform@1448161197:environment:production`. The application workflow pins this public subject and compares it with the GitHub token claim. It requires no separate subject secret or variable. The production job checks the protected environment and records its approval before exchanging the token for Azure access. Review any federation mismatch with the identity administrator before making changes. [GitHub OIDC subject reference](https://docs.github.com/en/actions/reference/security/oidc)

## Bootstrap plan after approval

Use an authorized read-capable Azure CLI session for the saved plan. Use the exact existing app client ID and resource IDs from the preflight. Keep Terraform state, plan and backups in an encrypted administrative workspace with restrictive permissions. Prefer the existing authoritative bootstrap state if one exists. For each of the three role assignments, compare principal, scope, role and conditions with Azure. If an equivalent assignment belongs to another root, reference its ownership and remove the duplicate declaration in a reviewed change. Import an exact live assignment into this root only after separate approval and after confirming there is no competing Terraform owner. An existing assignment appearing as an unexplained create, replacement or delete is a stop condition.

```sh
cd infrastructure/terraform/azure/bootstrap
umask 077
export ARM_SUBSCRIPTION_ID="$SUBSCRIPTION_ID"
export ARM_TENANT_ID="$TENANT_ID"
export TF_VAR_client_id="$CLIENT_ID"
export TF_VAR_secret_operator_group_object_id="<approved existing Entra group object ID>"
terraform init -lockfile=readonly
terraform plan -out=bootstrap.tfplan
terraform show -no-color bootstrap.tfplan
```

After authenticated preflight explicitly confirms absence, the separately reviewed creation path sets `TF_VAR_create_state_container=true` for the bootstrap plan. It can create one empty, private `tfstate` container, with destroy protection. If this root creates it, retain that setting for its authoritative state and later plans. If it already exists and belongs to another owner, keep the default false. A reviewed plan may also show approved missing assignments for Blob Data Contributor on `tfstate` and Contributor plus conditional Role Based Access Control Administrator on the deployment group. Provider auto-registration is disabled. Stop after review. Any later apply requires explicit authorization. The existing Entra app, federation, resource group, storage account are read-only references. The production container is a read-only reference unless the approved creation path is selected. An authorized completed bootstrap can expose just the required non-secret object IDs via `terraform output -json github_environment_variables`.

## Bootstrap state isolation and optional migration

Keep bootstrap state local and encrypted. A separate `bootstrap-state` container is optional and has no recorded approval. The production deployment identity has no bootstrap state access. Separate blob keys within `tfstate` would still allow a container-scoped principal to read both states.

After separate approval for an isolated container and migration, select an admin-only account outside the deployment resource group and verify that the GitHub principal has no inherited management or data access there. Freeze all writers, record the local state lineage and serial, and make an encrypted backup of the exact state bytes. Verify the destination container's access, retention and versioning before running these commands. The conditional create fails on an existing live blob. Also inspect the destination key for historical versions, snapshots and deleted entries before proceeding. Use an unused key if any history exists. The state upload is a state transfer operation and should run only under the approved bootstrap-state data-plane identity.

```sh
# Run from bootstrap, with a verified local default workspace and no backend override.
umask 077
test -n "$APPROVED_BOOTSTRAP_ACCOUNT" && test "$APPROVED_BOOTSTRAP_ACCOUNT" != tfstaterk || exit 1
test -d "$APPROVED_ENCRYPTED_BACKUP_DIR" || exit 1
backup="$(mktemp "$APPROVED_ENCRYPTED_BACKUP_DIR/bootstrap-state.XXXXXXXX")"
terraform state pull > "$backup"
jq -e '{lineage,serial}' "$backup"
az storage blob upload --account-name "$APPROVED_BOOTSTRAP_ACCOUNT" \
  --container-name bootstrap-state --name bootstrap.tfstate --file "$backup" \
  --auth-mode login --if-none-match '*' --overwrite false --output none
```

After successful upload, create the ignored `backend_override.tf` for an AzureRM backend with `use_azuread_auth = true`, `use_cli = true`, and `use_oidc = false`. Point Terraform at the new copy without copying state again.

```sh
terraform init -reconfigure -lockfile=readonly \
  -backend-config="storage_account_name=$APPROVED_BOOTSTRAP_ACCOUNT" \
  -backend-config=container_name=bootstrap-state \
  -backend-config=key=bootstrap.tfstate
terraform state pull | jq -e '{lineage,serial}'
terraform state list
```

Verify matching lineage, serial and resource inventory before enabling writes. If verification fails and no remote writes occurred, restore the original local configuration and the preserved state, and reinitialize the local backend. If remote writes occurred, freeze writers and reconcile the latest state and its versions before changing backends. Keep both copies protected and preserve the remote blob for investigation. Never force-copy or break an active lease.

## Configure the protected environment

Application deployment requires native GitHub environment approval. On a private repository, use an eligible GitHub Enterprise plan for required environment reviewers. The repository administrator protects `main`, then opens **Settings → Environments → production**. Configure **Required reviewers** with an authorized independent reviewer, enable **Prevent self-review**, and set **Deployment branches and tags** to allow only the `main` branch. After dispatch, that reviewer opens the run, chooses **Review deployments**, selects `production`, and approves the deployment. The image build checks that these protection rules are configured before starting. The Azure job separately checks the recorded approval before OIDC login. [GitHub environment setup](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments)

Keep the existing `CLIENT_ID`, `TENANT_ID`, and `SUBSCRIPTION_ID` GitHub secrets. Confirm their scope from the repository and environment secret metadata. Copy the two non-secret output keys from `github_environment_variables` into the production environment. Set these production environment variables:

| Variable | Value |
| --- | --- |
| `AZURE_NAME_PREFIX` | A globally unique 6–11 character lowercase alphanumeric prefix starting with a letter. |
| `AZURE_NETWORK_CIDR` | The approved VNet address range. |
| `AZURE_APPS_CIDR` | Dedicated Container Apps subnet, at least /27. |
| `AZURE_DATABASE_CIDR` | Dedicated PostgreSQL subnet, at least /28, disjoint from the apps subnet. |
| `AZURE_DATABASE_SKU` | Approved AzureRM PostgreSQL SKU available in the selected region. |
| `AZURE_DATABASE_ADMIN_LOGIN` | Approved PostgreSQL administrator login. |
| `AZURE_DATABASE_PASSWORD_VERSION` | Start at 1 and increment when rotating the administrator password through foundation apply. |
| `AZURE_ALERT_EMAIL` | Operations and budget alert address. |
| `AZURE_MONTHLY_BUDGET` | Approved monthly amount in the subscription billing currency. |
| `AZURE_DATABASE_OPERATOR_CIDRS` | Optional approved private operator routes as a JSON list of CIDRs. The default is empty. |
| `AZURE_BUDGET_START_DATE` | Approved start date at the first day of a month, midnight UTC. |

The foundation sends Blob access and Key Vault audit events to Log Analytics. The resource-group budget emits actual alerts at 50%, 75%, 90%, and 100%, and a forecast alert at 100%. Review the existing budgets before approving this one. Alerts do not cap spending. [Azure Cost Management budgets](https://learn.microsoft.com/en-us/azure/cost-management-billing/costs/tutorial-acm-create-budgets)

Set `AZURE_DATABASE_ADMIN_PASSWORD` as a protected environment secret. The foundation job uses it as an ephemeral input to PostgreSQL's write-only administrator password argument. The API and migration job use separate database users. Their passwords and the API signing key are provisioned directly into the role-scoped vaults. No Azure client secret is needed.

| Identity | Access |
| --- | --- |
| GitHub deployment principal | Contributor and conditional RBAC Administrator on the deployment group, Blob Data Contributor on the production state container, and repository writer on the API and web image repositories. The delegation condition limits workload roles and principal types. Secrets Officer may be assigned only to the nominated operator group. |
| API | API repository image pull, Secrets User on the API vault, and Blob Data Reader on the published container. It uses the scoped PostgreSQL runtime user. |
| Web | Web repository image pull. It calls the private API at the platform-generated origin. |
| Migration | API repository image pull and Secrets User on the separate migration vault. Its PostgreSQL login owns application schemas and applies DDL. |
| Product Factory worker | Dedicated identity reserved for the isolated worker. It has no production DB, vault or publishing role. |
| Storage publisher | Blob Data Reader on quarantine and Blob Data Contributor on published. It has no assignment to API or worker workloads. |
| Secret operators | Secrets Officer on each application vault. Azure Monitor uses its service-native integration and email action group. |

### Standing solo image publication

To authorize standing solo image publication, a repository administrator sets the repository Actions variable `AZURE_SOLO_PUBLISH_ENABLED` to `true`. This permits GitHub account ID `72733112` to start fresh manual `publish` runs from the current protected `main` commit. It has no automatic expiry. Remove the variable or set it to `false` to revoke authorization for future runs. Cancel any in-flight solo run separately if access must end immediately.

Keep the exact `main`-only production deployment branch policy and existing OIDC configuration. If a required-reviewer rule is configured, the guard still requires independent approval. The standing policy never authorizes migration, release, rollback, or Terraform operations. Review the run and both signed digests before any separately approved deployment.

### Time-limited solo migration planning

A separate solo authorization can run only `plan-migration` from the current protected `main` commit, through a fresh manual dispatch by GitHub account ID `72733112`. Leave the repository Actions variable `AZURE_SOLO_MIGRATION_PLAN` unset until the final `main` SHA and UTC expiry are explicitly approved. Then set its value to JSON with exactly two fields, `{"sha":"<approved main SHA>","expires_utc":"<YYYY-MM-DDTHH:MM:SSZ>"}`. The deadline must be within 24 hours of execution. An existing required-reviewer rule still controls approval.

Use candidate run `46332699869`. The workflow verifies its original source commit and checks the two pinned ACR digests and their signing attestations. It can use this candidate after the workflow changes without rebuilding or trusting mutable tags. It generates a migration Terraform plan and fingerprint. On the first plan Terraform may initialize an empty `migration.tfstate` key in the existing backend. It does not apply the migration plan, start a job, or touch foundation state.

Remove `AZURE_SOLO_MIGRATION_PLAN` after reviewing the plan or to revoke it for future runs. Cancel an in-flight run separately if necessary. Migration Apply and release retain their existing approval and candidate checks and require separate authorization.

## Plan, apply and release

1. Run **Azure Terraform validation** and review its result and the application validation jobs. Dispatch **Azure Terraform plan** for `foundation`. Once the plan and cost are approved, dispatch **Azure Terraform foundation apply** from protected `main`. That workflow calculates a fresh plan, rejects deletes and replacements, and applies the local saved plan in the same approved job. Plan files are never published as artifacts.
2. From an approved private connection to the new database, run [database-roles.sql](../../../scripts/azure/database-roles.sql) once as its administrator. Use TLS hostname verification. Set separate high-entropy passwords with psql's interactive `\password marketplace_migrator` and `\password marketplace_api` commands. The API role gets DML in application schemas. It cannot create schemas, change schema objects or edit EF's migration history. Future migrations introducing schemas must update the grants.
3. The authorized secret operator provisions `api-postgres` and `api-jwt-signing` in the API vault, and `migration-postgres` in the migration vault. Connection strings use the private PostgreSQL FQDN and `SSL Mode=VerifyFull`. Use the appropriate database login in each string, and generate at least 32 UTF-8 bytes for the signing key. To avoid command-line exposure, use `az keyvault secret set --vault-name "$vault" --name "$name" --file "$protected_file" --output none` from an administrative session. Place the file outside the repository with restrictive permissions and handle its disposal according to the operator policy. The vault references are versionless, so coordinate secret rotation with workload reload and smoke verification.
4. After foundation verification, launch approval and restoration of the protected application workflow, run `publish` in **Azure production application deployment**. The isolated build job builds the API and web images, runs the migration twice against disposable PostgreSQL, rehearses backup and restore, and tests same-origin routing. Trivy gates HIGH and CRITICAL vulnerabilities and image secrets, and exports both SBOMs. The protected job verifies archive checksums and image IDs, then signs and verifies the candidate digests using Cosign keyless OIDC. The migration job uses the API image with `--migrate-database`. Record the successful publication run and both digests. The workflow refuses a second successful publication for the same source commit.
5. Run `plan-migration` with that publication run ID. Review the plan summary, fingerprint and state metadata. Run `apply-migration` after separate approval with the same publication run ID, the reviewed lineage, serial and fingerprint, and `migration_reviewed=true`. Verify a private TLS database connection, the scoped roles, the migration vault secret and backup evidence before confirming the migration review. Apply uses the revalidated saved plan, then starts the Terraform-managed job without overriding its template and records the successful execution.
6. Run `plan-release` with the publication run ID and the successful migration run ID. Run `apply-release` after separate approval with both run IDs and the release plan's lineage, serial and fingerprint. The workflow checks that all runs belong to the same source commit and that migration succeeded for the same signed candidate. The API has internal ingress. The web app serves the public origin, and the smoke check exercises same-origin API and database readiness and catalogue access. Only after the requested revisions pass smoke verification does the workflow record the observed replicas, URLs, known-good ACR tag and digests. Keep those manifests for rollback. Configure production authorization and artifact handling before offering marketplace transactions.

Migration and release use separate keys in the existing backend. On a stack's first plan, Terraform can initialize an empty state in `tfstaterk/tfstate`. A populated key requires its known lineage and serial. Apply requires an existing state key and rejects changed state, a changed fingerprint, deletion, replacement, drift, import, or moves. Application plan summaries exclude raw state and plans.

Local Development sets `PLATFORM_API_URL` in the shell, `.env.local` or Compose. The production web app gets it from the Terraform-managed internal ACA ingress. A staging deployment needs separate state keys and access boundaries, a distinct Entra identity and federation, a staging environment, and distinct vaults and resources. There is no staging deployment workflow in this change. The server-side origin is evaluated at request time and is never injected through `NEXT_PUBLIC_`.

## Rollback and recovery

Dispatch **Azure production application rollback** with the previous successful release tag and both independently recorded digests from the GitHub job summary. The workflow verifies the source deployment succeeded, checks the ACR digests, requires an explicit database compatibility confirmation, reapplies the release root through Terraform and repeats the smoke check. Coordinate database schema changes using expand/contract migrations so an application rollback can reuse the current schema. The rollback workflow leaves the database schema and stored content intact.

For database loss or a backward-incompatible migration, stop deployment, retain the failed execution and Azure Monitor records, and identify the restore timestamp. Plan a separate, private Azure PostgreSQL PITR target in Terraform through a reviewed recovery change, then validate it in isolation before rotating the appropriate vault connections. Keep the original server until reconciliation is approved. For a state incident, suspend production dispatches, identify the affected key and blob version, and reconcile the real resource inventory before a reviewed state recovery. Never break an active lease. Restore, state recovery and alert delivery need an approved Azure drill before declaring operational readiness. [Azure PostgreSQL recovery](https://learn.microsoft.com/azure/postgresql/backup-restore/concepts-backup-restore)

## Current status

See the [launch implementation report](LAUNCH_VERIFICATION.md) for local evidence and live prerequisites. Production remains blocked. Before a full marketplace launch, implement production customer identity, the Azure Blob adapter and isolated Product Factory/publishing workloads. The image workflow defines identity-bound signing and verification. Review use of the public Sigstore transparency log for this private repository and verify a real candidate and rollback signature before launch. A signed source annotation does not constitute a standalone SLSA provenance attestation.
