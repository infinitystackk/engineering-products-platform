# Azure production launch verification

**2026-11-28 · Implemented locally. Cloud launch is blocked.** The workspace is on `main`. Az CLI, an authenticated Azure session and Docker are unavailable here. The authenticated GitHub connector could inspect the private repository, and the deployment workflow still returned 404 on remote `main`. No cloud Terraform plan, apply, state change, GitHub settings change, commit, push, or product publication occurred.

## Configuration and resource inventory

| Root or stage | Intended resources and evidence |
| --- | --- |
| Bootstrap | Reads existing `engineerings-product-platform-rg`, `tfstaterk` and the Entra principal identified by `CLIENT_ID`. Reads the private `tfstate` container by default. The conditional create path is disabled by default and permits one private container after absence is confirmed, with destroy protection. The three candidate grants are container Blob Data Contributor and resource-group Contributor plus a conditional delegation role. |
| Foundation | Central India VNet, delegated application and database subnets, reusable NSG module, private PostgreSQL DNS, private Flexible Server 16 and database, Consumption Container Apps environment, Basic ACR, separate ZRS artifact storage with private published and quarantine containers, two RBAC vaults, five managed identities, scoped grants, 30-day Log Analytics retention, audit diagnostics, action group, CPU alert, resource-group monthly budget. |
| Migration | On-demand Container Apps Job using a separate managed identity for ACR and its vault. The scoped SQL migration login is supplied through a reference to its own Key Vault secret. The job image is a verified digest and retries are explicit. |
| Release | Two non-root, digest-pinned Container Apps at 0–3 replicas each, HTTPS-only ingress, private API, public storefront, runtime-injected API origin, readiness/liveness probes and restart alerts. The smoke test sends a request to wake scaled-to-zero workloads before checking readiness. |
| Rollback | Authenticated lookup of a successful source run, independently supplied known-good digests, signature verification tied to the source commit, database compatibility confirmation, Terraform delete/replacement guard, and repeated health checks. |

Development continues via the local stack and browser fixture. Production reads runtime configuration and secrets from the deployment environment and vault references. The Azure roots use validated inputs and pinned provider selections with lockfiles. The tagging convention identifies the application and environment on new owned resources. Existing group, account, Entra app and federation are outside creation scope.

## Changed files

- Terraform under `infrastructure/terraform/azure` — bootstrap and its two mocked plan fixtures, foundation networking/database/registry/storage and budget, a reusable subnet security module, and the migration and release roots.
- GitHub Actions under `.github/workflows` — Azure validation, plan, apply, production deploy and rollback.
- Azure scripts — `preflight-read-only.sh`, `publish-images.sh`, `test-images.sh`, and `smoke-release.sh`.
- Deployment contract tests — `tools/tests/test_azure_deployment.py`.
- Runbook, verification documents, repository decisions and progress — `infrastructure/terraform/azure/README.md`, `PRE_BOOTSTRAP_VERIFICATION.md`, this report, `DECISIONS.md`, `IMPLEMENTATION_STATUS.md`, and `NEXT_TASK.md`.

## Terraform plan and state review

1. In an authenticated session, run `bash scripts/azure/preflight-read-only.sh` with the existing `CLIENT_ID`, `TENANT_ID` and `SUBSCRIPTION_ID` identifiers. The absence check for `tfstate` must succeed with Entra authentication. If present, review all blobs, versions, deleted entries and leases and reconcile authoritative owners and snapshots. A container access error blocks the preflight. Preserve the legacy `testate` container and its contents.
2. Production keys are `foundation.tfstate`, `migration.tfstate`, and `release.tfstate`. Any occupied key must be matched to its owning Terraform root and its protected lineage, serial and inventory evidence. An unrelated key or active lease is a stop condition. Bootstrap state stays encrypted and local. The optional isolated bootstrap migration remains separately gated and must never write to production state.
3. With provider registration already verified and working Azure/Graph read access, follow the [saved-plan commands](README.md#bootstrap-plan-after-approval). If `tfstate` exists, the mocked plan confirms the default path references it. If authenticated inventory confirms absence, select `TF_VAR_create_state_container=true` deliberately for the reviewed bootstrap plan. The second mocked plan confirms that path proposes one private container. No Azure plan ran. For either path, reconcile existing role assignments and approve only genuinely missing grants. Stop on any unexpected replacement, deletion, identity creation or request to change existing state.
4. Confirm Central India PostgreSQL SKU allocation and Container Apps quotas in the intended subscription. Verify private operator routing/DNS and storage permissions. Confirm the remaining Azure credit and expiry in the billing portal. Review the foundation plan and projected charges, preserving all existing resources. The GitHub principal must have narrowly scoped state data access and the reviewed deployment grants. Contributor at the deployment resource group also has management access over the storage account placed inside that group. Review the effective storage boundary before approving.
5. After the workflow diff is reviewed and publication is explicitly authorized, use the protected `verify-oidc` diagnostic. Compare the actual GitHub issuer, audience and subject with the existing credential using the [OIDC procedure](README.md#github-protection-and-oidc). Repository subject settings, secret metadata, environment reviewers, entitlement and Entra credentials are unverified. Leave federation and protection unchanged until authorized.

## Security review and Checkov disposition

Checkov 3.4.3 reported **32 passes, 26 failures, zero skips** in the final local scan. The rows below cover all policies from the earlier 24 findings and the additional findings. Several checks apply to multiple resources. **No exception is accepted and no rule is suppressed.** Any future exception needs its own approved scope, compensating control, owner, and expiry, with a decision before provisioning. These results do not establish regulatory compliance or production acceptance.

| Policy | Review, remediation and outstanding risk |
| --- | --- |
| CKV_AZURE_136 — PostgreSQL geo backup | 14-day PITR and a local logical restore are in place. Regional-loss protection remains open. Confirm supported geo backup, cost and restore region in the chosen SKU and subscription before a live drill. |
| CKV_AZURE_237 — ACR dedicated data endpoint | Basic lacks this feature. Entra repository-scoped access and signed digests address identity and image integrity. A separate endpoint or egress policy needs a Premium/network decision. |
| CKV_AZURE_233 — ACR zone redundancy | Confirm actual tier/region behavior and decide acceptable registry outage exposure. Preserve signed known-good images and approve resilience spend if required. |
| CKV_AZURE_167 — ACR untagged manifest retention | No auto-delete rule was enabled. Retention must distinguish rollback images and signature referrers from disposable candidates. Review a Basic-compatible retention process or Premium policy before enablement. |
| CKV_AZURE_164 — ACR trusted images | Implemented Cosign keyless signing and exact workflow identity/issuer/source/digest verification before migration, release tagging or rollback. No registry-native trust policy or live signature evidence exists. Review public Sigstore metadata exposure before first use. |
| CKV_AZURE_165 — ACR geo replication | The intended workload is single-region. Cross-region continuity remains a business decision and requires a reviewed registry/backup design. |
| CKV_AZURE_166 — ACR quarantine | High/critical and secret scans run before candidate push. The candidate cannot be promoted without signature verification. A registry-native quarantine mechanism is absent. |
| CKV_AZURE_163 — ACR scanning | Trivy image scanning and CycloneDX SBOMs are wired into GitHub Actions. A Defender registry plan or continuous post-push rescans are absent. Actual image scan and promotion evidence is blocked locally. |
| CKV_AZURE_139 — ACR public network | Basic is network-reachable. Anonymous pull and administrator credentials are disabled. Entra permissions are conditioned per repository. Private registry access requires Premium, Private Link and reachable runners. Decision remains open. |
| CKV_AZURE_33 — Queue logging | The artifact account uses Blob containers; no queue workflow is declared. Blob audit logging is configured. Confirm resource usage before considering a scoped Queue-only exception. |
| CKV_AZURE_59 — Storage public access | Anonymous nested Blob access and account shared-key auth are disabled. Network reachability remains open pending a private routing decision and live access tests. |
| CKV_AZURE_206 — Storage replication | Artifact storage moved to ZRS. It tolerates a zonal failure; cross-region replica/recovery is an open requirement. The existing state-account redundancy needs inspection. |
| CKV_AZURE_189 — Key Vault public network, both vaults | Vault identity access is isolated by workload and vault. Purge protection, soft delete and audit events are configured. Public network reachability remains an open risk. |
| CKV_AZURE_109 — Key Vault firewall, both vaults | No firewall allowlist was assumed for ephemeral runner and operator egress. Inventory approved paths and verify runtime references before restricting the vault endpoints. |
| CKV2_AZURE_32 — Key Vault Private Endpoint, both vaults | Private endpoints are absent. If policy requires network isolation, price two endpoints, DNS and approved access paths. Rerun workload secret retrieval and operator tests after the change. |
| CKV2_AZURE_33 — Storage Private Endpoint | No private endpoint in the artifact design. Private data-plane connectivity and the existing state runner path remain approval and verification items. |
| CKV2_AZURE_57 — PostgreSQL Private Endpoint | PostgreSQL uses delegated private VNet integration, private DNS and disabled public access. NSG rules limit PostgreSQL access to the workload/service subnets and approved operator routes. Verify absence of public reachability and private access. A Private Link policy tests a different networking model. |
| CKV2_AZURE_21 — Blob read logs | Quarantine/published access is emitted by the Blob-service diagnostic setting including StorageRead, StorageWrite and StorageDelete. Checkov still flags both containers, plus the optional production-state container. Live audit ingestion for artifacts and existing state must be verified independently. |
| CKV2_AZURE_1 — Storage customer-managed key | Platform encryption remains the baseline. Key ownership and rotation requirements need an explicit decision before a customer-managed-key plan. |
| CKV2_AZURE_31 — NSGs, both subnets | Both subnets are associated through the reusable module. Checkov still reports these links. Validate the ARM graph after a reviewed plan, including application platform egress and operator connectivity. |

[ACR tier and access capabilities](https://learn.microsoft.com/en-us/azure/container-registry/container-registry-skus) · [PostgreSQL delegated private networking and NSGs](https://learn.microsoft.com/en-us/azure/postgresql/network/concepts-networking-private) · [Sigstore signing](https://docs.sigstore.dev/cosign/signing/overview/)

## Service selection and Central India estimate

No production services were provisioned. These are intended tiers and indicative rates, not charges or a credit balance.

- **Frontend and API:** Container Apps Consumption, zero minimum replicas. Free static hosting cannot preserve the current Next.js same-origin server routing, cookies, runtime configuration and private backend as a static export. The migration job runs on demand. [Static Web Apps hybrid limitations](https://learn.microsoft.com/en-us/azure/static-web-apps/deploy-nextjs-hybrid) · [Container Apps billing](https://azure.microsoft.com/en-us/pricing/details/container-apps/)
- **Database:** Smallest approved available burstable SKU. `B_Standard_B1ms` at USD 0.0245/hour plus 32 GiB at USD 0.131/GiB-month is **USD 22.08/month** at 730 hours. Capacity and billing, including backup overage, are unverified.
- **Registry:** Basic at USD 0.1666 per day, about **USD 5.07/month**. Premium was about **USD 50.69/month** at the earlier Central India retail meter, before endpoints, data processing, private DNS and runner access. Basic and Standard lack Private Link. Endpoint costs are hourly plus data processing. A new region-specific Private Link quote is pending because the retail query returned HTTP 429. [Private Link pricing](https://azure.microsoft.com/en-us/pricing/details/private-link/)
- **Storage, Key Vault, DNS and monitoring:** Existing state account plus separately scoped ZRS artifacts. Allow roughly **USD 3–8/month** at very low data volumes and log ingestion, including private DNS zones, diagnostic logs and metric alerts. Egress, retained versions, backup overage, private connectivity, and log ingestion scale with usage. No NAT Gateway, VMs, AKS or application gateway is planned.

Estimated **USD 30–35/month** with low usage inside available Container Apps grants, or **USD 46–52/month** with 200 active hours on both baseline replicas and the unused grant. Sustained active minimum-sized instances could reach **roughly USD 105–115/month** before extras, enough to exhaust an approximately USD 200 two-month credit. Estimates exclude taxes and unverified subscription pricing. Terraform budget alerts are 50%, 75%, 90% and 100% actual plus 100% forecast. They are not a spend cap. Verify balance, expiry, quotas and price before spending. [Azure Retail Prices API](https://learn.microsoft.com/en-us/rest/api/cost-management/retail-prices/azure-retail-prices)

## Test and release evidence

| Check | Result |
| --- | --- |
| Terraform format, provider schemas and plans | **PASS locally.** Terraform 1.11.4 formatted and validated all four roots. Two mock bootstrap plan tests passed. An authenticated Azure plan is blocked. |
| Workflow lint, Bash syntax and deployment contracts | **PASS locally.** actionlint, Bash syntax and 17 tooling tests passed, including signature fail-closed rollback and GitHub gate fixtures. No remote production workflow dispatched. |
| API, migration and backup | **PASS locally.** 85 API tests, disposable PostgreSQL migration and retry, logical `pg_dump` and restore into a fresh database, matching migration history and a successful query as the restricted API role. Azure PITR and production rollback remain unverified. |
| Browser, runtime configuration and packages | **PASS locally.** 19 regular Playwright cases and the separate missing-origin case, API and frontend builds, and local package output checks. npm audit reported zero vulnerabilities for the existing lockfile. |
| Docker, Trivy, SBOMs and Cosign | **BLOCKED for execution.** Docker is unavailable. The workflow scans built images and attaches CycloneDX SBOMs to the protected build artifact. Verified candidate signing and rollback paths are present. No live image was scanned, signed or verified. |
| Production deployment and smoke | **BLOCKED.** No application URL or production health results. The deployment verifies web `/api/platform/status`, internal API liveness and database readiness, catalogue fetch, and ready revisions before recording a successful release. |
| Marketplace readiness | **BLOCKED.** Existing product malware and publication controls were preserved. Azure Blob runtime adapter, production customer identity and isolated product workflows remain open for a full marketplace launch. Existing private packages were not published. |

Before deployment, obtain an authenticated preflight, evidence of usable credit and quota, repository review and workflow publication authorization, and resolution or explicit approval for the open security decisions. An approved, non-destructive live plan is required, followed by successful image and identity checks. Leave the subscription billing plan and all existing state intact.

## Infrastructure-only deployment handoff — 2026-11-28

The published source inspected for this phase was `eff226efba32d7a49a3fcd8cb971b241e8723e59`. Authenticated GitHub readback listed 12 active workflows and no queued or in-progress runs at inspection. It reported an unprotected `main`, returned HTTP 404 for the `production` environment and branch-policy lookups, and confirmed immutable OIDC subjects and the repository secret names `CLIENT_ID`, `TENANT_ID`, and `SUBSCRIPTION_ID`. The expected environment subject is `repo:Ravi-kumar532@72733112/engineering-products-platform@1448161197:environment:production`. Compare it to the existing `github-engineering-marketplace-deployer` federated credential before proceeding. The live Entra credential and Azure subscription were not accessible during this preflight.

### Launch freeze and dedicated deployment

The local change introduces `.github/workflows/azure-infrastructure.yml` as the sole dispatchable infrastructure workflow. Other definitions have inert triggers that match no push branch or tag. Their original definitions are retained as comments. At launch, restore the original source by stripping the `#| ` prefix after the marker (bare `#|` represents an empty line), then explicitly re-enable the appropriate workflows after authorization.

**The freeze is in force on GitHub.** Following explicit authorization, GitHub confirmed that all 12 existing workflow registrations are manually disabled and that `azure-infrastructure.yml` is the sole active registration. The reversible freeze was published at `954a11db2747aef071c1621c73ec14ba7e47d14e`. No queued or active runs and no run on that commit were found.

The private repository uses GitHub Free. Both branch protection and branch-rules endpoints returned HTTP 403 with an upgrade-or-public-repository requirement. The `production` environment still returns HTTP 404, and the owner is the sole listed collaborator. The repository needs supported branch protection and an eligible private-repository environment with independent reviewers before dispatch. No hosting plan, repository visibility, secret or collaborator access changed.

The infrastructure workflow is manual, production-gated and serialized. It runs Terraform formatting and backend-free schema validation before invoking the selected infrastructure operation. It has no application build, test, migration execution, image publishing or release automation. The preflight operation lists existing state metadata and storage protections without initializing an Azure backend. Plan and apply require an existing, unlocked state blob matching the approved lineage and serial. They never create a parallel backend. Migration and release infrastructure plans additionally require independently verified existing image digests. Foundation planning requires the existing protected PostgreSQL administrator password secret.

Plan results contain resource actions, proposed SKU labels where available and a fingerprint. Raw plan and state are not published. Following explicit spend approval, a fresh production apply dispatch takes the reviewed fingerprint and applies its runner-local saved plan only when the canonical plan matches; a changed plan, deletion, replacement or import fails closed. Review the exact source commit, existing Azure inventory and cost before providing a fingerprint. An infrastructure apply can define a migration job without executing it.

| Readiness check | Status |
| --- | --- |
| Dedicated workflow and local trigger freeze | Published and verified. Only the dedicated manual workflow is active. |
| Authenticated Azure preflight and OIDC | Blocked by GitHub protection eligibility and access to live Azure evidence. Immutable GitHub subject settings and three required secret names were verified without reading values. |
| Plan reviewed, spend approved and infrastructure deployed | Blocked. No cloud plan, apply or live Azure resource verification occurred. |
| Application deployment and launch | No application workflow or migration was started in this phase. Launch readiness is not established. |

The earlier Central India estimate of USD 30–35/month for low usage or USD 46–52/month for the modeled moderate workload remains provisional. Confirm actual credit, supported SKU, exact planned resources and security residuals before authorizing spend.

Local infrastructure checks passed for Terraform formatting, all four provider-schema validations, workflow lint and Bash syntax. Checkov reported 32 passes and 26 failures, with no suppressions. The [finding-by-finding security review](#security-review-and-checkov-disposition) remains applicable. Public Key Vault and registry access need a decision, ACR continuity depends on tier and recovery requirements, and the PostgreSQL private-endpoint rule does not account for the existing delegated private subnet design.

## GitHub Free infrastructure dispatch

The only active workflow accepts fresh manual dispatches on `main`. It verifies the 12-workflow freeze through GitHub's authenticated API and checks the immutable branch subject
`repo:Ravi-kumar532@72733112/engineering-products-platform@1448161197:ref:refs/heads/main`.
The three existing GitHub secrets supply OIDC identifiers. The existing Entra federation must accept this exact issuer, audience and subject. Live acceptance, backend ownership and state inventory are unverified.

The workflow checks storage security and recovery controls in Central India before using `tfstaterk/tfstate`. The reviewed lineage, serial, stack, source SHA and plan content bind each apply to its plan. Plans that introduce a potentially billable resource, modify or replace existing resources, import or move state, or show drift fail closed. The release stack cannot apply through this infrastructure workflow because release would start application workloads.

Only `azurerm_container_app_job.migration` can be opted into cleanup. An apply must create it and verify the same resource in Terraform state and Azure. A seven-day GitHub artifact records its Azure ID and run/state provenance. Run `cleanup-plan` against its creation run and current state metadata, then use the reviewed fingerprint for `cleanup` on the same workflow revision. Cleanup checks for any recorded job executions, validates the precise ID in the destroy plan and confirms absence in Azure and state. It preserves resources when verification fails.

Terraform format and validation passed in all four roots. Workflow lint, shell syntax and four focused plan-guard tests passed. Checkov reported 32 passes and 26 failures with zero skips. The existing scan findings remain open, including ACR network isolation and supply-chain controls, vault and storage network isolation, storage logging, and geo-redundant backup. PostgreSQL uses a delegated subnet with public access disabled. The subnet NSGs use a module. Those implementations should be considered when evaluating the private-endpoint and NSG findings.

No live Terraform plan, apply, application deployment or cleanup was performed.

## Fresh West India infrastructure

The current workload target is `westindia`. The existing backend can remain in its own region. There are no workload state files to migrate. A first `plan` without lineage or serial may initialize an empty state through Terraform's Azure backend lease. It fails if state tracks resources or outputs. The plan summary records the new lineage, serial and fingerprint for apply. Existing populated state always requires explicitly reviewed metadata. The workflow never applies bootstrap or release.

OIDC authenticates Azure control-plane operations and is the default for Blob access. The workflow falls back to `AZURE_STORAGE_ACCOUNT_KEY` only when its OIDC read of the backend container fails, a key is already configured and the storage account permits key authentication. Terraform receives the key through the step environment. The container's privacy, HTTPS, TLS, encryption, versioning and recovery settings still have to pass. The preflight checks that the subscription advertises both Container Apps environments and PostgreSQL Flexible Server in West India.

The create-only foundation plan permits the existing declared workload resources, including budget, logging, RBAC, and private networking. Vault and artifact Blob data planes have public access disabled and use private endpoints and DNS. Artifact operators need a routed network and DNS access to work with vault secrets or artifacts after launch. No workloads or database migration jobs are started by foundation.

The remaining scan findings cover Basic ACR controls that require a different tier or separate service, signing and scan controls, regional database backup capabilities, customer-managed storage encryption, and rule coverage for existing diagnostics and delegated PostgreSQL networking. Storage uses ZRS and Blob and Queue diagnostic categories are enabled. The Terraform plan and actual provider availability must be reviewed before spending. Existing runtime identity federation and state storage are preserved.

## Apple Silicon deployment runner

The infrastructure workflow targets the repository runner `engineering-products-mac` with the `self-hosted`, `macOS` and `azure-terraform` labels. It verifies ARM64 in the job and uses temporary per-run Azure CLI and Terraform configuration directories. The existing `ARM_ACCESS_KEY` repository secret is available as a backend-only fallback when Entra Blob access fails and the storage account allows key authentication. `AZURE_DATABASE_ADMIN_PASSWORD` is available for foundation planning. PowerShell is unnecessary for the OIDC, backend and Terraform steps.

Keep the runner online during deployment. If it was started interactively, run `./run.sh` from its runner installation directory. If it was installed as a service, run `./svc.sh start` there. When the runner is no longer needed, stop it, then use **Settings → Actions → Runners → engineering-products-mac → Remove** and follow the removal command displayed there.

### Remaining Checkov findings

| Controls | Current disposition |
| --- | --- |
| `CKV_AZURE_136` | PostgreSQL has 14-day point-in-time recovery. Geo-redundancy needs West India capability evidence and a cost and recovery decision. |
| `CKV_AZURE_237`, `233`, `167`, `165`, `139` | ACR Basic lacks the requested dedicated endpoints, Premium resilience and retention configuration, geo-replication and Private Link. Public network reachability remains open. Anonymous pull and admin credentials are disabled and role assignments are repository-scoped. |
| `CKV_AZURE_164`, `166`, `163` | Existing image workflows define digest signing and verification, Trivy vulnerability and secret gates, and SBOMs. The disabled workflows produced no launch evidence. Registry-native quarantine and continuously managed scanning remain open. |
| `CKV_AZURE_33`, `CKV2_AZURE_21` | Workload Queue and Blob diagnostic settings declare read, write and delete categories through Azure Monitor. The Queue rule inspects legacy account logging. The Blob rules still flag both workload containers and the optional bootstrap state container. Verify audit ingestion on the workload and existing backend separately. |
| `CKV_AZURE_206`, `CKV2_AZURE_1` | Artifact storage uses ZRS and platform-managed encryption. Cross-region recovery and customer-managed keys need lifecycle and cost decisions. |
| `CKV2_AZURE_57` | PostgreSQL uses delegated VNet integration, private DNS, disabled public network access and workload/operator source restrictions. The rule expects the separate Private Link design. |
| `CKV2_AZURE_31` | The NSG module attaches to application, PostgreSQL and private-endpoint subnets. The private endpoint subnet enforces NSG policies. Verify live links before clearing any finding. |

### Live preflight on the Mac

GitHub assigned [run 46166333424](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46166333424) to `engineering-products-mac`. Runtime architecture and tool setup passed, as did the GitHub immutable claim check. Azure Login reported “No subscriptions found”. Terraform and backend preflight were skipped, and the run removed its per-job credential directory successfully. Verify the tenant and subscription values and inspect the existing service principal's effective access using Azure Portal **Subscriptions → target subscription → Access control (IAM) → Check access**. Preserve the current app, federation and role assignments while diagnosing access.

The repository contains the three OIDC secrets, the database administrator secret and the optional backend key. It has no Actions variables. Enter the existing approved settings under **Settings → Secrets and variables → Actions → Variables** using the names checked by `scripts/azure/infrastructure-only.sh`. Foundation remains unplanned. There is no application URL or deployed resource cost to verify.

### Fresh dispatch after subscription access was granted

Attempt 2 of run `46166333424` reused its original `main` dispatch. The first-attempt check rejected it. A fresh dispatch is required for each operation. [Run 46169430824](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46169430824) passed the dispatch guard and immutable branch claim check. Azure accepted OIDC, exposed the expected enabled subscription and tenant, and confirmed the subscription Contributor assignment was to the service principal authenticated by `CLIENT_ID`. All four Terraform roots initialized with the backend disabled and validated on the Mac.

The foundation remains configured for West India. The repository does not yet have the twelve required foundation variables. Use approved values from the actual Azure environment:

| Repository variables | Terraform purpose |
| --- | --- |
| `AZURE_NAME_PREFIX`, `AZURE_DEPLOYMENT_PRINCIPAL_ID` | Resource naming prefix and existing deployment service-principal object ID |
| `AZURE_NETWORK_CIDR`, `AZURE_APPS_CIDR`, `AZURE_DATABASE_CIDR`, `AZURE_PRIVATE_ENDPOINT_CIDR` | VNet and the three workload subnet ranges |
| `AZURE_DATABASE_SKU`, `AZURE_DATABASE_ADMIN_LOGIN`, `AZURE_DATABASE_PASSWORD_VERSION` | Regional PostgreSQL SKU and administrator configuration |
| `AZURE_ALERT_EMAIL`, `AZURE_MONTHLY_BUDGET`, `AZURE_BUDGET_START_DATE` | Operations contact and approved budget configuration |

`AZURE_DATABASE_OPERATOR_CIDRS` is optional and defaults to an empty list. Subscription Contributor excludes role-assignment creation. The identity will need separately verified authorization for the workload role assignments before apply. No role assignment was created or changed in these runs.

[Diagnostic run 46169601987](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46169601987) reached the existing private `tfstate` container using OIDC Blob access. Blob soft delete and container soft delete were enabled. Blob versioning was disabled. The recovery guard stopped the run before remote Terraform initialization, West India availability checks or planning. No backend settings or other Azure resources were changed.

### Backend recovery and West India verification

[Run 46172385650](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46172385650) confirmed OIDC access to the expected subscription and private backend container. Blob versioning and both soft-delete controls passed. The configured subnets met the size, containment and non-overlap checks. Azure returned zero visible subscription VNets. The application subnet is delegated to Container Apps, the database subnet to PostgreSQL, and the private endpoint subnet enforces NSG network policies.

The provider API reported both Microsoft.App and Microsoft.DBforPostgreSQL as NotRegistered. Their resource-type catalogs did not advertise West India in this subscription response. Region and SKU availability therefore remain unverified. No remote initialization, workload state write, plan, apply, or destructive operation ran.

### Central India foundation selection

The [authenticated catalog run](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46174372853) returned Central India and South India as the common India regions. Central India has a public Hot ZRS Blob meter. The retail PostgreSQL storage rate was US$0.131 per GB-month in Central India and US$0.1737 in South India. The representative B1ms compute and Basic registry rates tied. This comparison uses public retail meters and estimates, and does not select or approve a database SKU.

The foundation, workflow and post-apply checks now use Central India. Regional services move together in the proposed configuration. The existing resource group, backend, network ranges, identities and role-assignment topology remain in place. Preflight reads the supporting provider catalogs, SKU capabilities, and visible network inventory before Terraform can initialize its remote backend.

[Central India preflight](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46174633601) verified the regional resource catalog, StorageV2 Standard_ZRS, and Container Apps Consumption. Azure advertised the Burstable SKU `B_Standard_B1ms` among its options. The configured PostgreSQL SKU was absent from the capabilities response. Supporting namespaces reported as NotRegistered were Microsoft.ContainerRegistry, Microsoft.KeyVault, Microsoft.Network, Microsoft.ManagedIdentity, Microsoft.OperationalInsights, and Microsoft.Insights. The preflight gate retained the existing remote state and blocked initialization.

The [foundation plan dispatch](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46174764285) confirmed the same registration and PostgreSQL SKU blockers and rejected the monthly budget because it was not a positive plain number. Both dispatches stopped before remote initialization. Terraform produced no plan or resource change counts.

### Read-only OIDC IAM verification

After implementation review, dispatch **Azure infrastructure only** on `main` with `operation=verify-iam` and `stack=foundation`. This operation shares the fresh-dispatch, workflow-freeze and immutable OIDC guards. It reads Azure Resource Manager authorization metadata and skips Terraform setup, state access and deployment. It uses the existing OIDC principal and no new secret.

The verifier checks the exact resource-group delegation and its five-role ServicePrincipal condition. At the resource group and each of the five intended target scopes, it inspects the applicable principal, inherited and group-derived assignment inventory, caller permissions and deny assignments. It stops on inaccessible metadata, a scope ARM cannot evaluate, an unsupported condition, or a potentially applicable deny. A successful read-only result is evidence about the current permission metadata. It cannot guarantee a later Azure authorization decision or future policy state.

Once live IAM verification succeeds, run a fresh foundation preflight and plan. Compare the commit, lineage, serial, fingerprint and resource actions against the reviewed baseline. Any code promotion changes the commit bound into the workflow fingerprint and requires fresh plan review.

[Run 46241436547](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46241436547) verified OIDC and stopped at an ambiguous resource-group delegation check. The proposed diagnostic reads the direct grant from the resource-group scope inventory before comparing it with the effective assignment views. It reports missing and duplicate grants, condition mismatches, unsupported condition syntax and unreadable ARM metadata separately. The existing permissions and deny checks still gate all nine requests. Review the proposed diff before publishing and dispatching it.

[Run 46242006709](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46242006709) confirmed one matching direct grant and stopped at unsupported condition syntax. The proposed verifier change records one escaped `Azure ABAC condition evidence` line after the exact grant and condition version are identified. It preserves public ABAC syntax and the five approved role IDs, redacts other values, and reports the redaction count. Verification still evaluates the original ARM condition in memory. Approve publication and one `verify-iam` dispatch before using the resulting evidence to assess the actual syntax and any remaining authorization checks.

[Run 46248392044](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/46248392044) verified the exact five-role ServicePrincipal policy and group scope delegation, then stopped on an unclassified authorization read at the registry target. The verifier now reports sanitized ARM status and error codes. When scoped ARM metadata explicitly reports a missing resource, it independently checks the target with its provider's resource GET, verifies the nearest existing parent's effective permissions, and checks descendant grants and denies from the resource-group inventory. It labels this evidence prospective. Access denials, ambiguous failures, existing resources with unreadable metadata, and covering denies fail closed.

### Private AKS artifact account and runtime access

The release uses the existing resource-group account named `<AZURE_NAME_PREFIX>artifacts`. It requires public network access, anonymous Blob access and Shared Key authentication to be disabled. The Helm API workload uses the selected account's private `quarantine` and `published` containers through its `marketplace-api` federated workload identity. The existing Mac runner checks DNS and HTTPS reachability and anonymous rejection. Those checks require control-plane read access to the storage account and do not demonstrate data-plane authorization. No AKS cluster is currently available, so the checks have not run against the production path.

Existing foundation configuration grants the API workload `Storage Blob Data Reader` on `published` for downloads. Seller upload and controlled promotion currently execute inside the API process. They additionally need `Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read` and `Microsoft.Storage/storageAccounts/blobServices/containers/blobs/write` at each of the two container scopes. Before enabling those workflows, review a container-scoped role for those actions, verify the actual assignment and exercise authorized upload and promotion with the workload identity. A role assigned only to the separate publisher identity does not serve the API process. Do not grant account-wide access or delete permission through this path.
