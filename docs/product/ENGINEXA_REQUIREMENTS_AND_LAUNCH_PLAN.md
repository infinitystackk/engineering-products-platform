# ENGINEXA — Project Requirements & Launch Execution Plan

**Tagline:** Engineering the next generation.  
**Business identity:** Global engineering solutions marketplace  
**Document version:** 1.0  
**Status:** Mandatory product requirements baseline

> **Execution rule:** This document is the source of truth for Enginexa product scope and launch work. Before every implementation task, read this document and the relevant repository status/code. If a request conflicts with it, identify the conflict and ask before changing scope. Update this document when an owner-approved requirement changes.

## 1. Product vision

Enginexa is a global, self-service marketplace where engineers, independent creators, consultants and companies publish engineering solutions for others to discover, purchase and use. A solution is an engineering outcome or reusable asset: a small diagnostic utility, script, migration toolkit, template collection, operational playbook or complete end-to-end implementation.

Examples:
- Azure DevOps organisation-to-organisation migration toolkit.
- Tool to find variables referenced by consumed Azure Pipelines YAML/templates.
- Production-grade Kubernetes platform bundle.
- CI/CD migration kits, Terraform foundations, database migration and rollback packages.
- Observability, incident response, FinOps, DevSecOps, DataOps, MLOps, LLMOps and AIOps solutions.

The marketplace sells solutions to engineering problems, not merely software downloads.

## 2. Product goals and first-launch non-goals

### Goals
1. One marketplace for buyers and sellers.
2. Seller onboarding, listing creation, versioning, moderation and publication.
3. ZIP packages and Git-based solution references.
4. Search and discovery by problem, category, technology, platform and delivery type.
5. Free and paid listings, with secure purchase and delivery controls.
6. Server-side entitlements for every controlled download/repository delivery.
7. Protection of artefacts, private repositories, buyer data and seller IP.
8. Clear prerequisites, compatibility, evidence, license, version and support terms.
9. Creative, futuristic, modern, AI-inspired UI that remains accessible and usable.
10. Initial staging setup target: ₹0, reusing the existing Mac/Docker Desktop and free options where feasible. This is not a promise that production can operate at zero cost.

### Not in first launch
- Freelance bidding/job marketplace or creator-for-hire workflow.
- Running arbitrary uploaded code, scripts, pipelines or Terraform on behalf of buyers.
- Automatic cloning/mirroring of every private Git provider.
- Guaranteeing every listing is production-ready.
- Building every engineering category as an executable native product before the marketplace works.
- Anonymous unrestricted uploads or downloads.
- Live paid checkout until a real provider, verified webhooks and entitlement integration are complete.

## 3. User roles and permissions

### Buyer
Register/sign in; browse/search/filter; inspect listing details, prerequisites, compatibility, evidence, license, support and price; acquire free/paid solutions according to launch mode; view orders and library; access only entitled versions; download versioned artefacts; review verified purchases; report unsafe, infringing or misleading listings.

### Seller
Complete seller onboarding; maintain profile; create/edit own drafts; upload ZIP or submit supported Git references; provide descriptions, categories, tags, price, prerequisites, evidence, license and support terms; submit for review; respond to change requests; publish only after approval; create immutable new versions; view sales and fee statements when commerce is enabled. Sellers cannot grant themselves moderator/admin privileges or modify another seller's listings.

### Administrator/moderator
Review sellers/listings; approve, reject or request changes with reasons; suspend/archive listings; inspect scan evidence; handle reports/disputes; inspect orders/entitlements with restricted permissions; search audit records. All sensitive actions are role-protected and audited. Admin MFA is mandatory for production.

## 4. Listing and catalogue requirements

Every listing must include:
- Unique listing and seller IDs; title and short summary.
- Problem statement, target outcome, detailed scope and exclusions.
- Primary/secondary categories, tags, technologies and platforms.
- Delivery type: ZIP, Git source, documentation, templates or bundle.
- Included components/files and explicit exclusions.
- Supported versions and compatibility matrix.
- Prerequisites, permissions, dependencies and external costs.
- Installation/implementation guide and validation instructions.
- Evidence, test environment/date and what was not tested.
- Risk/impact classification: read-only, configuration-changing, infrastructure-changing or destructive potential.
- Free/paid price, currency, license and usage rights.
- Support policy, seller identity, version, release date and changelog.
- Moderation/publication state, checksum and immutable release reference.

Do not permit unsupported claims such as “production-ready”, “secure” or “zero downtime”. Sellers must state test scope, required permissions/costs, rollback steps for changes, third-party dependencies and licence rights. Secrets, customer data, private keys and unauthorised proprietary assets are prohibited.

Categories are data-driven and initially include Infrastructure & Cloud, DevOps/CI/CD, Azure DevOps/GitHub, Kubernetes/Helm/GitOps, Platform Engineering, Security/DevSecOps, Monitoring/Observability, DataOps/DBOps, MLOps/LLMOps/AIOps, FinOps, Migration/Modernisation, Developer Utilities/Troubleshooting, Architecture and Runbooks.

## 5. Delivery formats

### ZIP — first-class MVP
Seller uploads a versioned ZIP. The service authenticates seller and checks ownership; enforces upload and expanded-size limits; stores in private quarantine; inspects archive entries without executing; rejects absolute paths, traversal, unsafe links, special files, conflicting paths and suspicious expansion ratios; computes SHA-256 and manifest; records scan/validation metadata; requires moderation; then promotes approved immutable bytes to private published storage. Downloads require buyer entitlement. Never execute uploaded content during ingestion, inspection or moderation.

### Git URL
Start with allowlisted public repository providers/URL formats. Record provider, URL, ref and immutable commit SHA. Seller confirms ownership/distribution rights. Never accept pasted access tokens or expose credentials. A moving branch is not a version. A paid Git listing must deliver a controlled snapshot or provider-authorised access; a plain public URL is not a secure paid-delivery mechanism. Private repository support is deferred until OAuth/app installation and access controls are implemented. URL fetching must be SSRF-safe: block localhost/private/link-local/metadata addresses, validate redirects and DNS, bound time/size/file count, and never execute repository hooks or build scripts.

### Other bundles
Documentation, scripts, Terraform, YAML, JSON, policies, diagrams, test fixtures and runbooks can be packaged together. Every release has a manifest and checksums.

## 6. Buyer experience

Public marketplace home, category pages, search/results, listing details, seller storefront, registration/sign-in, terms/privacy/support. Search by problem wording/title/tags/category/platform/seller; filter by category, price, delivery, compatibility, validation and rating; sort by relevance/newest/price/rating. Only active published listings appear.

Listing detail shows problem, audience, deliverables/exclusions, prerequisites, compatibility, instructions preview, evidence/status, risk/permissions, version/changelog, price, license, support, seller and verified reviews.

Buyer area includes orders, receipts/references, purchased library, entitled version, download history, release updates and reports. Entitlement is tied to buyer/listing/release/order and policy. New versions do not silently mutate purchased bytes.

Reviews are restricted to verified buyers, with defined eligibility/edit rules, moderation/reporting, and no seller self-reviews. Reviews do not constitute Enginexa certification.

## 7. Seller experience

Seller onboarding status: pending, approved, rejected or suspended. Listing lifecycle:
**Draft → Validation → Submitted → In review → Changes requested / Rejected / Approved → Published → Suspended / Archived.**

Only authorised moderators/publishers transition review states. Every transition records actor, reason and timestamp. Published versions are immutable; new uploads create new versions with checksum, manifest, validation and moderation evidence. Seller dashboard shows listing/review state, upload/version status, sales, fee breakdown and support/report queue. Payouts appear only after provider integration.

## 8. Pricing, commerce and entitlements

Listings can be free or paid. Currency/tax display must be explicit. Previously discussed commercial assumptions (owner confirmation required before live billing): 0.5% publication fee based on published price and 5% commission on completed purchases. Define free-listing fees, refunds, chargebacks, taxes, provider fees and currency conversion before charging.

Suggested order states: Created, PendingPayment, Paid, Failed, Cancelled, RefundPending, Refunded, Disputed. Payment success must be verified server-to-server using authenticated provider webhooks/API; browser redirects are never proof. Webhooks must be signature-verified, idempotent and replay-safe. Do not store card data.

Entitlement is created only after verified payment or approved free acquisition. Check entitlement on every download/access request. Support expiry/revocation for refunds, fraud or policy action. Use short-lived authorised URLs or authenticated streaming; never expose permanent public artefact URLs. Audit delivery events.

**Paid-launch gate:** Paid checkout remains disabled until a real provider is selected, sandbox-tested, webhook-verified and connected to server-side entitlements. Mock checkout is not acceptable. A free-only launch is allowed if paid listings/checkout are disabled or clearly unavailable and free acquisition still creates entitlement.

## 9. Security, trust and compliance

- Private quarantine separated from published storage; strict file/size limits.
- Archive traversal/decompression-bomb protection; malware, secret and licence scanning where available; immutable bytes, checksums and scan tool/version metadata.
- No uploaded code execution on API/web hosts.
- Production identity provider, secure sessions, MFA for admins, least-privilege RBAC, seller ownership checks, account isolation tests.
- Protect against CSRF, XSS, SSRF, SQL injection, path traversal, upload abuse and rate-limit bypass.
- TLS, secure headers, secret management/rotation, audit logs; no secrets in source, logs or browser storage.
- Dependency, container, SAST, secret and IaC scanning.
- Git URL host allowlist, DNS/redirect validation and private-IP blocking.
- Explicit trust states: seller-declared; package/checksum validated; security scan passed/failed/not run; tests passed/failed/not supplied; reviewed by Enginexa with scope/date. Avoid vague “verified” guarantees.
- Before commercial public launch: Terms, seller agreement/IP warranty, buyer licence, privacy/retention, refund/dispute, takedown/infringement, vulnerability reporting, tax/invoice/payout policies and support contact. Obtain legal/accounting review for launch jurisdictions; this document is not legal advice.

## 10. Admin and moderation

Provide seller queue, listing review with package metadata and scan evidence, approve/reject/request changes/suspend/archive with reasons, reports/abuse handling, user/role management, restricted order/entitlement inspection, audit search/export and category/tag management. Separate moderator, support, finance and super-admin permissions. High-risk actions require reason and audit record; admin access requires MFA and re-authentication for sensitive actions.

## 11. Creative UI/UX — futuristic and AI-inspired

The experience should feel like a premium next-generation engineering and AI solutions exchange: distinctive, precise, technical and trustworthy—not a generic admin template or noisy sci-fi game.

Visual direction:
- Midnight/ink backgrounds, restrained gradients, electric cyan/blue/violet accents.
- Subtle grids, nodes, signal/data-flow motifs.
- Glass panels sparingly, strong contrast, generous spacing.
- Product cards clearly show category, delivery type, price, validation status and seller.
- Purposeful motion for transitions/progress only; respect reduced-motion preferences.
- Responsive desktop/tablet/mobile; dark-first showcase with light theme support.
- Suggested palette: navy #101B35, cyan #16B8D4, slate #64748B, cloud #F4F7FB, violet #7957E8, success #19A974.
- Typography: Inter/Manrope for UI; JetBrains Mono for code and technical metadata.

Homepage: hero/tagline; problem-first search (“What engineering problem are you solving?”); category discovery; featured solutions; how it works; seller invitation; trust/safety; policy/support footer.

Screens: public home/browse/search/listing/seller profile/auth; buyer dashboard/orders/library/download/reviews/profile; seller onboarding/dashboard/listing wizard/upload progress/version/sales; admin moderation/seller review/reports/users/orders/entitlements/audit.

AI-assisted search/drafting may be added later and must be optional, labelled and grounded. Keyword search must work without an LLM. AI must not fabricate compatibility, quality or security scores. Listing wizard should autosave and show validation. Upload UI must distinguish quarantine/scanning/approval. WCAG 2.2 AA is the target: keyboard access, semantic controls, visible focus, contrast, labels and screen-reader support. All loading/empty/error/success states must exist. No mock controls may masquerade as live operations.

## 12. MVP scope and acceptance criteria

### P0 — required for controlled public launch
1. Production-grade registration/login and role separation.
2. Seller onboarding and ownership enforcement.
3. Public catalogue, search, filters and listing detail.
4. Seller draft/listing/version workflow.
5. ZIP upload to private quarantine with bounded, non-executing inspection.
6. Moderation state machine and audit.
7. Private artefact storage, checksum and immutable version records.
8. Free acquisition and entitlement-controlled downloads.
9. Real paid checkout only if provider/webhooks/entitlements are proven; otherwise free-only.
10. Buyer orders/library/download history.
11. Admin moderation and audit.
12. Listing prerequisites/license/support/compatibility/evidence.
13. Responsive, creative and accessible UI.
14. Backups, restore test, monitoring, incident/contact process and security review.
15. Legal policies and operational ownership.

### P1 — early enhancement
Git public repository URL with pinned commit and controlled snapshot; verified-buyer reviews; release notifications; seller analytics/fee statements; advanced search; malware/secret/dependency/licence scanning integrations if not already a P0 risk gate; seller organisations; bundles/promotions.

### P2 — later
Private Git OAuth/app integrations; SBOM/provenance/signatures; AI semantic search and listing assistance; paid implementation/customisation; isolated managed execution/deployment only with explicit consent, quotas, approvals and rollback.

### Journey acceptance
**Seller:** creates draft, uploads bounded ZIP, receives validation/checksum, cannot self-approve, and approved listing alone becomes public. Unsafe archives remain unpublished.  
**Buyer:** sees full listing details; free acquisition creates server-side entitlement; paid entitlement only follows verified payment; duplicate webhook cannot duplicate orders/entitlements.  
**Download:** anonymous, wrong buyer, expired or revoked entitlement is denied; valid buyer receives exact release; every attempt is audited and checksum matches.  
**Admin:** role-protected moderation with reason/audit; suspended listing is not discoverable/downloadable subject to refund policy.  
**UI:** responsive, keyboard accessible, real API state; no client-only purchase success or fake integrations.

## 13. Architecture guidance

Reuse and assess the existing repository stack rather than rewrite by default:
- ASP.NET Core 10 modular API; PostgreSQL 16 / EF Core.
- Next.js 15, React 19, TypeScript.
- .NET workers for bounded asynchronous validation/scanning.
- Docker Compose for local staging; private filesystem storage for development only; production requires private object storage/equivalent.
- GitHub Actions CI.

Logical modules: Identity/Access; Buyer/Seller Accounts; Catalogue/Search; Listing/Version; Upload/Quarantine/Validation; Moderation; Orders/Payments; Entitlements/Delivery; Reviews/Reports; Notifications; Admin/Audit.

Core entities: User, Role, SellerProfile, BuyerProfile, Listing, ListingVersion, Category, Tag, Artifact, ArtifactManifest, ArtifactScan, ValidationEvidence, Order, OrderLine, PaymentAttempt, PaymentEvent, Refund, Entitlement, DownloadGrant, DownloadAudit, Review, Report, ModerationDecision, SellerFeeLedger, AuditEvent.

Invariants: every seller write checks ownership; every admin action checks role and audits; releases are immutable; paid delivery always checks server-side entitlement; payment events are idempotent/provider-verified; uploads are data and never executable input to platform hosts; public catalogue exposes active published listings only.

## 14. Execution plan — dependency order

### Phase 0: baseline and decisions
- Inspect current main/develop history and working state; do not blindly merge/reset.
- Audit actual code, migrations, tests, CI and runtime against this document.
- Create traceability matrix: implemented / partial / missing / unverified / blocked.
- Decide identity provider; free-only vs paid launch; payment provider if paid; currencies/countries; fee/refund/tax rules; ZIP limits/retention; Git provider scope; legal/support owner.
**Exit:** decisions recorded, gaps evidenced, safe branch plan.

### Phase 1: domain/API
- Finalise listing/version/artifact/order/entitlement/moderation models.
- Implement ownership-protected listing CRUD, immutable versions, catalogue/search APIs, seller onboarding and moderation transitions.
- Add integration and migration tests.
**Exit:** seller submits; moderator approves; published listing appears via real API.

### Phase 2: secure ZIP
- Implement private quarantine adapter and limits.
- Inspect archives safely; reject traversal, unsafe links, special files, expansion bombs.
- Compute checksum/manifest; integrate malware/secret/licence scanning or gate uploads pending risk acceptance.
- Persist immutable release and evidence; implement retention/deletion.
**Exit:** safe and malicious fixtures tested; quarantine never public.

### Phase 3: free acquisition and delivery
- Implement free acquisition, orders, entitlements, revocation and buyer library.
- Implement authenticated download/short-lived grants.
- Test anonymous, wrong buyer, revoked, expired and valid cases.
**Exit:** only entitled buyer receives exact release; all attempts audited.

### Phase 4: paid commerce (only if selected)
- Select provider; create checkout server-side.
- Verify webhook signatures; idempotent payment/order state.
- Handle failure/refund/dispute/chargeback.
- Entitle only after verified payment.
- Define and implement 0.5% publication fee and 5% commission after fee/tax/refund decisions.
- Sandbox test success/failure/duplicate/replay/refund/dispute.
**Exit:** end-to-end sandbox payment and entitlement pass. Live mode needs explicit owner approval.

### Phase 5: Git delivery
- Allowlist providers/URLs; implement SSRF-safe validation.
- Pin commit SHA; confirm rights/licence.
- Deliver controlled snapshot or provider-authorised access.
- Add private repo OAuth only as separate secured increment.
**Exit:** exact pinned commit delivered only with entitlement; no credential leak.

### Phase 6: storefront and portals
- Implement Enginexa design system and components.
- Build responsive homepage, search/category/listing pages.
- Build seller wizard/upload/version, buyer orders/library, admin moderation.
- Add keyboard/screen-reader/reduced-motion checks.
- Remove or label sample data/simulated actions.
**Exit:** complete buyer/seller flows against real APIs on desktop/mobile.

### Phase 7: quality/security/operations
- Unit, API integration, migration, browser E2E and purchase/download tests.
- Dependency/SAST/secret/container/IaC scans.
- Threat model uploads, Git URLs, checkout, entitlements and tenant isolation.
- Verify rate limits, audit, monitoring, backup/restore, migrations, TLS/OIDC/MFA/secrets.
- Pilot with invited sellers/buyers.
**Exit:** no unresolved critical/high findings; launch tests and restore/runbooks pass.

### Phase 8: deploy and launch
- Prepare staging configuration/secrets; deploy with restricted ingress/admin.
- Run smoke tests and synthetic buyer/seller/download journeys.
- Confirm monitoring, backups, alert routing and rollback.
- Publish legal pages/support contact; seed permitted quality listings.
- Invite pilot users, fix critical defects.
- Obtain explicit owner approval before production exposure, paid services or live payments.
**Exit:** real buyer/seller journeys work, no mock payment/delivery, platform is operable.

## 15. Launch NO-GO conditions

Do not launch publicly if private/unpublished listings leak; sellers can modify others' listings; ZIP processing can execute code or escape quarantine; paid downloads bypass entitlement; browser redirects prove payment; ordinary users reach admin APIs; production identity/secrets/TLS are missing; restore has not been tested; critical/high security findings remain; legal/support/takedown paths are absent; or UI presents simulated actions as real.

A free-only public launch is acceptable if paid listings/checkout are disabled, free acquisition creates entitlements, secure delivery/moderation work, and users are told paid transactions are unavailable.

## 16. Cost and staging

Initial staging budget is ₹0. Reuse existing Mac (8 GB RAM), Docker Desktop and Cloudflare Tunnel/Access approach. Quick Tunnel URLs are temporary; local availability depends on Mac uptime/network. Free tiers can change and may require billing details. ₹0 staging does not mean ₹0 production. Do not register a domain, provision paid cloud resources or activate live payments without explicit approval. Keep the local stack lean.

## 17. Repository baseline and verification caveat

At preparation time, remote repository metadata showed:
- Repository: `Ravi-kumar532/engineering-products-platform`.
- Main: `08ddc3201489b9534984c91afc4b53f17637a5d3`.
- Develop: `33c91579af9520cd5bbefb6b22212e7cf3805b50`.
- No open PRs reported.
- Branch comparison reported develop behind main by 91 commits; reconcile before integrating; never blindly merge/reset.
- Existing status documents reported foundations in API/PostgreSQL, Product Registry/catalogue, manifest/archive validation, ZIP Product Factory, authenticated vendor draft/upload/publish, identity/workspace/audit/workflow, storefront and engineering consoles.
- Reported gaps included production OIDC/customer lifecycle, orders/payments/webhooks/entitlements/customer downloads, production object storage/scanning/retention, complete admin/seller portals, Git provider delivery, simulated UI areas and CI/runner reliability.

This is an audit starting point, not proof of current functionality. This plan was prepared from remote metadata/status documentation; no application build, tests, migrations, browser tests or runtime verification were executed while drafting it. Revalidate all status against current source and test evidence before implementation.

## 18. Delivery governance and definition of done

For every increment, link requirement → code → migration → tests → UI. Keep changes small; preserve branch history. A page/DTO alone does not make a feature complete. Record commit SHA and CI run. Distinguish implemented, CI-passed, runtime-verified, security-reviewed and production-approved. Never perform production deployment, paid resource creation, live payment activation or destructive infrastructure action without explicit owner approval.

Launch-ready means: seller can onboard/publish/version; buyer can find/understand/acquire; delivery is private, entitled and version-correct; payment matches free-only/paid mode; moderation/audit/legal/support exist; UI is responsive/accessibile and real; security/CI/migrations/backup/restore/operations gates pass; owner approves launch.

## Appendix A: initial demonstration solutions

1. **Azure DevOps organisation migration:** ZIP with scripts, mapping, validation, runbooks, prerequisites, permissions, dry-run and rollback guidance, and non-production evidence.
2. **Consumed pipeline variable finder:** scanner for YAML/templates, supported syntax/limitations, output examples with source references, and tests for nested templates, parameters and variable groups.
3. **Production Kubernetes platform bundle:** Terraform/Helm/GitOps, architecture/threat model, supported versions, network/identity/secrets/policy/observability/backup/upgrade, validation/rollback/runbooks and cost/permission assumptions.

## Appendix B: decisions still required

1. Identity provider and production login.
2. Free-only or paid launch; if paid, provider, countries and currencies.
3. Publication fee treatment for free listings/refunds.
4. Commission calculation relative to taxes/provider fees.
5. Refund, chargeback, payout and tax policy.
6. ZIP limits, supported formats and quarantine retention.
7. Git provider(s) and private-repository scope.
8. Launch jurisdictions, legal entity, seller verification and privacy retention.
9. Review eligibility, report handling and moderation SLA.
10. Public hosting/budget approval; staging remains ₹0.

**End of requirements baseline.**

---

## Owner-approved MVP mode — 2026-11-10

The owner has approved a **free-only MVP**.

- Marketplace listings offered for acquisition in the MVP must be free.
- Buyer acquisition must create a durable, server-side entitlement to the exact published release.
- Every marketplace download must authorize the signed-in buyer against that entitlement and release.
- **Checkout is disabled.** Paid listings, payment initiation, payment provider integrations, payment webhooks, refunds, payouts, publication fees and purchase commissions are out of MVP scope.
- Do not show a fake checkout, payment form, simulated payment success or misleading purchase button. If paid functionality is visible in future UI, it must be clearly marked unavailable and must not create an order or entitlement.
- Do not build payment infrastructure as a prerequisite for free acquisition.
- Paid commerce can be reconsidered only through a separate explicit owner decision and requirements update.
- The Infrastructure Factory's complete-provider source archive is an internal validation artifact only during this MVP. Customer-facing delivery remains the authenticated free demo of up to three selected modules; the complete provider bundle stays unavailable, with no checkout or payment route.

This decision supersedes the unresolved “free-only vs paid launch” item in Appendix B for the MVP. All other owner decisions remain open and must not be inferred.
