# Architecture Decision Records

This file records decisions that materially affect architecture or delivery. Add new decisions rather than silently rewriting accepted constraints.

## ADR-0001: Start with a modular monolith
- Status: Accepted
- Date: 2026-11-06
- Context: The platform is an early-stage marketplace and should avoid the operational cost of premature service decomposition.
- Decision: Build one logically modular platform application. Keep module boundaries explicit and split deployables only when supported by operational or scaling evidence.
- Consequences: Simpler local development and deployment; module boundaries and dependency direction must be enforced through code organization and tests.

## ADR-0002: Prefer free and open-source tooling initially
- Status: Accepted
- Date: 2026-11-06
- Context: Minimize recurring operating and AI costs during initial development.
- Decision: Prefer free/open-source tools and local development. Do not create paid infrastructure without explicit approval.
- Consequences: Initial workflows should run locally or on available free tiers; document any unavoidable paid dependency before adoption.

## ADR-0003: Keep payments in sandbox until explicit approval
- Status: Accepted
- Date: 2026-11-06
- Context: Payment activation has financial and compliance implications.
- Decision: Implement provider abstractions and sandbox flows first. Do not activate live payments without explicit owner approval.
- Consequences: Production credentials and live payment activation are out of scope for unattended development.

## ADR-0004: Product builds are untrusted workloads
- Status: Accepted
- Date: 2026-11-06
- Context: The Product Factory will build packages from multiple languages and potentially external product repositories.
- Decision: Use command allowlists, timeouts, isolated build environments, dependency and secret scanning, and no production credentials in build jobs.
- Consequences: Product Factory execution design must treat all product content and build scripts as untrusted.

## ADR-0005: AI & Data is one versioned product with solution domains
- Status: Accepted
- Date: 2026-11-26
- Context: AIOps, MLOps, LLMOps, and DataOps must form the solution taxonomy of one engineering product, rather than independent dashboard-only product entries.
- Decision: Publish one AI & Data product manifest and central solution catalogue. Group independently installable, versioned solutions under the four domains. Record cloud compatibility, technology, deployment model, and maturity per solution. A domain label does not assert that a solution exists; planned domains have no executable entries. Use the existing marketplace artifact/package and private review lifecycle.
- Consequences: Do not add AIOps, MLOps, LLMOps, or DataOps as standalone product cards or pretend workspaces. Keep cloud-native implementations provider-specific. Mark a solution production-ready only after install, configuration, execution, tests, package verification, deployment/security checks, and operational documentation have evidence. A shared offline CLI can be cross-cloud-compatible as an input contract but must not be called a cloud integration.

## ADR-0006: Do not select an AWS/GCP provider without a sustainable $0 database and artifact path
- Status: Accepted for this deployment task
- Date: 2026-11-26
- Context: The deployment request requires ongoing $0 spend, a durable PostgreSQL database and private package storage for India-near users, excludes Azure and excludes temporary trial credits.
- Decision: Do not select or provision AWS or Google Cloud until a compatible database and artifact-storage design meets the stated cost and durability constraints. Current GCP free quotas cover Cloud Run compute but not a perpetual Cloud SQL PostgreSQL instance; Cloud Storage's free allowance is US-region-only. The current AWS Free account plan is time-limited and closes unless upgraded. Neon Free is an authorized separate-provider option for evaluation; its account/project still needs to be configured, and authorization does not permit GCP egress overages.
- Consequences: Deployment status remains `BLOCKED_BY_COST_REQUIREMENT`. Do not create partial cloud infrastructure or describe the marketplace as deployed. Neon evaluation is authorized; next verify its region, capacity, recovery, object access and cross-cloud network cost. Obtain explicit approval before accepting any billable GCP egress or other overage. The app must gain a tested object-storage adapter before using ephemeral container compute.


## ADR-0007: Use AWS Mumbai for the first paid deployment implementation
- Status: Accepted; deployment authorized when AWS account context and protected release prerequisites are available
- Date: 2026-11-26
- Context: The owner selected AWS production in `ap-south-1` and later accepted the published scenario estimates and launch strategy. Azure and Google Cloud are out of scope for this milestone.
- Decision: Build and deploy the AWS-specific implementation using the small-launch operating model while preserving PostgreSQL, Product Factory, private package storage and existing authorization gates. Do not use a hardcoded credential or bypass protected production approval.
- Consequences: This direction supersedes ADR-0006's earlier provider-selection hold. The previous USD 24.53 estimate omitted Amplify SSR and multi-AZ Secrets Manager endpoint charges. Accepted planning estimates are USD 44.46 very-low, USD 59.19 small-launch, and USD 129.26 high-usage per month including GST planning. Small-launch is the initial operating model. If a final plan exceeds the upper planning reference, disclose the difference before adding capacity/services. Current status is `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` and `BLOCKED_BY_TECHNICAL_FAILURE`; no AWS CLI/account context is configured in this workspace.

## ADR-0008: Terraform and GitHub OIDC own the Azure deployment path

- Status: Accepted for the Azure implementation. Live Azure bootstrap and provisioning require separate authorization.
- Date: 2026-11-28
- Context: The owner requested Azure production infrastructure using Terraform, GitHub Actions and environment-bound Microsoft Entra workload federation.
- Decision: Isolate local-first administrator bootstrap state from GitHub-managed foundation, migration and application state. Use the protected `production` environment on `main`, short-lived federation, narrowly scoped RBAC, versionless Key Vault references and server-side API configuration. GitHub Actions releases validated image digests and runs the existing Terraform-managed migration job before applying the application root.
- Consequences: The AWS implementation and its planning record are preserved. Production Azure work requires approved cost and account settings, bootstrap, live OIDC verification, database role and vault provisioning, and a successful approved GitHub Actions execution.

## ADR-0009: Reuse the existing Azure backend and deployment principal

- Status: Implemented locally. Live verification and provisioning are pending authorization.
- Date: 2026-11-28
- Decision: Reference the existing deployment group, `tfstaterk/tfstate` and Entra service principal. Keep bootstrap state encrypted and local until a separate admin-only state account is approved. Preserve the existing GitHub secret names and use authenticated GitHub policy and rollback lookups.
- Consequences: Establish existing role and state ownership before planning changes. The protected workflow must compare the actual GitHub subject to the approved existing Entra credential before any production Terraform operation.

## ADR-0010: Use tfstate and verify signed deployment candidates

- Status: Implemented locally. Production activation is pending evidence and approvals.
- Date: 2026-11-28
- Decision: Correct the production backend to `tfstaterk/tfstate`, retain isolated local bootstrap state, and make container creation an explicit plan option after absence is proven. Prefer Central India Consumption and Basic ACR for the baseline. Verify candidate image signatures against the production workflow identity and source commit before migration, deployment or rollback.
- Consequences: Legacy state remains under its current owner. Confirm regional capacity, credits, private-network requirements, and accepted security controls before any production change.

## ADR-0011: Limit pre-launch workflow execution to Azure infrastructure

- Status: Implemented locally. Remote freeze and deployment remain blocked.
- Date: 2026-11-28
- Decision: Preserve existing workflow definitions under an inert launch freeze and use one manual protected dispatch for infrastructure preflight, plan and approved apply. Require an unlocked state blob with approved lineage and serial, reject unsafe changes, and bind apply to the reviewed plan fingerprint.
- Consequences: Publish only after existing GitHub workflow registrations are verified disabled. Keep plan and state contents off GitHub artifacts. Application workflows resume only after explicit launch authorization.

### GitHub Free amendment

The dedicated infrastructure workflow uses a fresh main-only dispatch and an exact immutable branch OIDC subject without GitHub environment or branch-protection dependencies. Apply permits only narrowly defined infrastructure creates. Cleanup requires a verified creation record and a reviewed deletion plan for the explicitly temporary manual migration job. Other workflows remain frozen until launch authorization.

### Fresh West India foundation amendment

Use the existing backend infrastructure with newly initialized workload state and deploy workloads only to West India. The reviewed foundation plan can create its declared resources and private networking. Keep create-only apply, protected cleanup provenance and exact deletion checks. Prefer identity-based Blob access and support an optional existing account key solely for the state backend.

### Self-hosted runner amendment

Route the sole active workflow to the dedicated Apple Silicon runner. Validate its identity and architecture and isolate Azure and Terraform data for each job.

### Central India foundation target

Select Central India for the fresh foundation. The authenticated Azure provider catalogs advertise both required services in Central India and South India. Public retail rates and the existing Standard_ZRS storage requirement favor Central India among those candidates. Verify subscription SKU availability and provider registration before initializing the remote backend.

### Single AKS cluster for initial production

Use one Central India AKS cluster in the existing resource group and VNet. Keep the marketplace API, including its authentication routes, in the existing modular monolith. Deploy the storefront and API through Helm, and run migration as a separately approved job using the signed API digest. Existing API and migration identities bind to separate Kubernetes service accounts. No separate worker or publisher entrypoint was found in the signed application sources, so those services require a confirmed image and runtime contract before they can be deployed.

## ADR-0012: Expose the AKS application through one Standard Load Balancer and F5 NGINX controller

- Status: Selected and implemented locally; Azure activation requires separate approval.
- Date: 2026-12-12
- Context: The marketplace needs public host-based HTTPS for its storefront and API while preserving the AKS private Kubernetes API, private data services, existing CNI Overlay/Cilium network, and 110 MiB package upload boundary.
- Decision: Reuse AKS's Standard Load Balancer with one Terraform-managed static Standard IPv4 and one F5 NGINX Ingress Controller OSS Helm release. Keep app and ClamAV Services as `ClusterIP`. Limit ingress watching to the marketplace namespace and use a non-default class. Use cert-manager with Let's Encrypt HTTP-01, approved DuckDNS hostnames, and no DNS API token. Avoid the retired community `ingress-nginx` project and avoid adding a separate Application Gateway.
- Consequences: The IP and narrow AKS identity permission add Azure resources and cost; the two controller replicas and cert-manager consume existing node capacity. F5 controller lifecycle remains an operator responsibility. DNS, certificate issuance, Terraform Apply, and Kubernetes deployment remain explicit production gates. Application Gateway for Containers remains a future option if managed L7 operations or WAF needs justify its additional resources, dedicated subnet, and cost.
