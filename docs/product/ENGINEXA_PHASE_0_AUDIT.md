# Enginexa Phase 0 — Repository Baseline Audit

**Review date:** 2026-11-10  
**Requirements baseline:** [ENGINEXA_REQUIREMENTS_AND_LAUNCH_PLAN.md](ENGINEXA_REQUIREMENTS_AND_LAUNCH_PLAN.md)  
**Repository:** `Ravi-kumar532/engineering-products-platform`  
**Audited source branch:** `main`  
**Audited source commit:** `1c92ca2ef6e326d3e4c332457ca7adf454418a5d`  
**Audit branch:** `audit/enginexa-phase-0`

## 1. Executive result

**Phase 0 status: IN PROGRESS — source inventory and initial traceability completed; owner decisions and executable verification remain open.**

The repository contains substantial platform foundations: ASP.NET Core 10 API, PostgreSQL/EF Core persistence, Next.js storefront and Admin Portal, local identity/session flows, vendor onboarding, seller listing management, ZIP package inspection/quarantine, release publication, moderation, audit, and engineering-product workspaces.

It is **not yet an MVP-ready Enginexa marketplace**. The critical marketplace loop is incomplete: there are no order/payment/entitlement domain records or APIs, no free-acquisition flow, and no buyer entitlement-controlled download of a published marketplace release. Production identity and production operations are also not ready.

This is a source/configuration review. No build, test, migration, browser, container, or runtime command was executed as part of this audit.

## 2. Repository and branch baseline

| Item | Observed state |
|---|---|
| Repository visibility | Private |
| Default branch | `main` |
| `main` | `1c92ca2ef6e326d3e4c332457ca7adf454418a5d` |
| `develop` | `33c91579af9520cd5bbefb6b22212e7cf3805b50` |
| Branch comparison | `main` is 92 commits ahead of `develop`; `develop` is 0 commits ahead of `main` |
| Open pull requests | None returned |
| Branch protection metadata | GitHub branch listing reports `protected: false` for both branches. Detailed protection settings could not be read by the connected integration; confirm directly in GitHub before relying on required checks. |
| Repository inventory | 534 tree entries; 9 GitHub Actions workflow files; 17 EF Core migration files including the model snapshot; API test project and web/admin Playwright projects are present. |

**Branch recommendation:** Do not merge `develop` into `main`. The comparison indicates that `develop` is an ancestor of `main`, with no unique commits to preserve. Keep this audit isolated. After owner confirmation and branch-policy review, `develop` can be fast-forwarded to the audited `main` commit; do not force-push or reset it.

## 3. CI and verification evidence

The latest workflow run on the audited `main` commit is [run 42691494320](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42691494320), named **API and PostgreSQL validation**.

- The run conclusion is `failure`.
- All four jobs report `runner_id: 0`, an empty runner name, and an empty steps list.
- No checkout, build, migration, test, or smoke-test step ran in those jobs.

**Interpretation:** this run is evidence of runner allocation/initialization failure, not evidence of a source-code test failure. It also does not establish that the source passes. Re-run the workflows after runner availability is restored and record the actual step-level result.

Workflow coverage observations:
- `compose-validation.yml` runs on pushes to all branches and PRs targeting `main` or `develop`.
- `web-validation.yml` runs on PRs targeting `main`/`develop`, but its push trigger is limited to `develop`. A direct push to `main` does not independently trigger this frontend workflow.
- Existing API tests, Playwright tests, Terraform validation and PowerShell validation workflows are useful foundations, but none should be treated as passing for this baseline without successful run evidence.

## 4. Requirements-to-code traceability

Status meanings: **Implemented** = source path exists for the stated slice; **Partial** = some required behavior exists but acceptance criteria are incomplete; **Missing** = no corresponding marketplace implementation found in the audited source; **Unverified** = source exists but execution/security/operational evidence is absent.

| Requirement area | Status | Evidence and gap |
|---|---|---|
| API, database and migrations | Partial / source present | ASP.NET Core 10 API, PostgreSQL/EF Core, health checks and migrations exist. Current migrations and integration tests have not been executed against this baseline. |
| Buyer identity and production login | Partial; production blocked | Local registration/login is Development/Testing-only. Production registration/login endpoints return 503. External JWT validation is configured, but `Authentication:Authority` and `Authentication:Audience` are blank in committed defaults and no production IdP is selected/configured. |
| Roles and tenant context | Partial | Vendor, publisher, tenant-admin and platform-admin role policies exist. Current account model/documentation describes one user associated with one tenant; production role provisioning and stronger multi-organization membership remain open. Admin MFA is not evidenced. |
| Seller onboarding | Implemented foundation | Authenticated vendor-onboarding request/status and admin decision endpoints/UI exist. Approval/suspension is represented separately from ordinary tenant access. |
| Seller profile and listing workflow | Partial | Vendor profile/listing create, edit and submit endpoints exist. Listing approval, rejection, changes-requested, visibility disable/restore and audit controls exist in Admin. Listing metadata does not yet cover every required field in the Enginexa baseline (for example structured prerequisites, risk/impact, test evidence, support terms, validation/rollback instructions and explicit deliverables/exclusions). |
| ZIP upload and inspection | Partial; meaningful foundation | Vendor-authenticated ZIP upload, 100 MiB package limit, manifest validation, SHA-256, bounded archive-entry/expanded-size checks, unsafe-path and link/special-file checks, private quarantine and private published-file promotion exist. Configured inspection defaults are 1,000 entries, 500 MiB expanded total and 100 MiB per entry. |
| ZIP security and operations | Partial / unverified | Inspection is structural and does not execute uploaded content. No malware, secret or licence scanning integration, quarantine retention/cleanup workflow, scan evidence/tool-version record, or production object-storage adapter was found. Current product artifact storage is local filesystem storage documented for development. |
| Release and moderation separation | Partial | A vendor can upload and technically publish a validated release; third-party listing visibility still requires moderator approval. This separation is useful, but the complete immutable release governance and operational evidence still need acceptance testing. |
| Public catalogue | Partial | API list/detail and filters for category, text query, tag, platform, licence and sort exist. Storefront home and catalogue detail pages exist, but the detail page is a minimal release summary rather than the complete buyer decision page required by the baseline. |
| Buyer acquisition, orders and receipts | Missing | No order, order-line, payment-attempt, payment-event or refund DbSet/domain/API was found in the audited API model. No free-acquisition workflow or buyer order history exists. |
| Marketplace entitlements and downloads | Missing — P0 blocker | No marketplace entitlement/download-grant model or API was found. The existing tenant artifact download endpoint is tenant-admin scoped and is not a buyer entitlement check for published marketplace releases. |
| Buyer library and download history | Missing | No buyer library, entitled release view, download history or release-update workflow was found. |
| Payments | Missing — paid launch disabled | Listing pricing fields exist, but no provider integration, signed webhook verification, idempotent payment event processing, reconciliation or payment-derived entitlement flow was found. No mock checkout should be introduced. |
| Git URL delivery | Missing | No allowlisted Git provider intake, pinned commit SHA, safe snapshot or paid Git delivery implementation was found. This remains P1 per the requirements baseline. |
| Admin and moderation | Partial | Admin Portal and API support user/role administration, vendor onboarding review, listing moderation/visibility, audit and a read-only operations inventory. Commerce, refunds, finance reconciliation, payouts, full catalogue configuration and durable worker controls are not implemented. |
| Enginexa storefront and design system | Partial | Next.js storefront, catalogue routes, account/vendor areas and separate Admin Portal exist. Current public branding remains “Engineering Products Platform”, not Enginexa. Search-first discovery and full buyer/seller marketplace journeys are incomplete. |
| Accessibility and responsive UX | Unverified / partial | Responsive styling and reduced-motion handling exist in the frontend. WCAG 2.2 AA has not been audited against the acceptance criteria; successful browser test evidence is not available for this baseline. |
| Security controls | Partial | Server-side authorization, ownership checks, audit events, rate-limited local auth, archive bounds and private local storage exist. CI-enforced SAST, secret/dependency/container/IaC scanning, SBOM/provenance, production MFA, threat-model evidence and production secret management are not established as launch gates. |
| Production deployment and operations | Missing | Compose config explicitly runs the API in Development. No production Compose overlay/platform deployment configuration, backup/restore proof, production alert ownership, or Cloudflare Tunnel/Caddy staging ingress is present in the audited tree. |
| ₹0 / 8 GB Mac staging | Partial; stack needs slimming | Database/API/web/admin ports default to loopback, which is appropriate for local use. The default Compose stack also starts infrastructure and DataOps workers plus Prometheus/Grafana; there is no demonstrated lean profile for the 8 GB host. Grafana retains a weak fallback password if the environment variable is omitted. |
| Legal, support and trust policies | Missing / owner decision | No launch-ready buyer terms, seller/IP agreement, privacy/retention, refund/dispute, takedown/infringement, vulnerability reporting or tax/payout policy set was found. Legal/accounting review and an operational support owner remain required. |

## 5. P0 launch blockers

These gaps prevent a controlled public marketplace launch under the committed requirements:

**Owner decision recorded (2026-11-10):** MVP is free-only; checkout, paid listings, payments, webhooks, refunds, payouts and fees are disabled/out of scope. This resolves the free-only vs paid-mode decision; no paid capability is authorized.

1. **Production identity:** select and configure an OIDC provider, production browser sign-in, role provisioning and mandatory admin MFA.
2. **Free acquisition and entitlements:** implement buyer acquisition, persisted server-side entitlement, version binding, revocation and audit.
3. **Secure marketplace delivery:** implement a buyer-facing release download path that checks entitlement on every request and returns only the exact entitled immutable release.
4. **Release safety:** add quarantine lifecycle/retention and appropriate malware/secret/licence scanning or explicitly documented risk controls before public uploads.
5. **Buyer journey:** implement complete listing detail, buyer library, acquisition/order state and download history.
6. **Seller/listing completeness:** capture required prerequisites, compatibility, evidence, risk, deliverables/exclusions, instructions, support and licence terms.
7. **Admin/operations:** close moderation/audit, backup/restore, monitoring, incident/support and operational ownership gaps.
8. **Security/legal launch gates:** complete security review and required legal/support policies.
9. **Verified CI:** obtain successful API/migration, web/admin build, browser, container and security validation evidence on the actual audited commit.

Paid checkout must remain disabled until a real provider, verified webhooks, idempotency/reconciliation and entitlement integration are complete. A free-only launch is allowed by the requirements baseline.

## 6. P1 and later scope

- P1: allowlisted public Git references pinned to immutable commit SHA and delivered as controlled snapshots; verified-buyer reviews; release notifications; seller analytics; enhanced search; seller organizations.
- P2: private Git integrations; SBOM/provenance/signatures; optional AI semantic search and listing assistance; managed execution only with explicit consent and isolation controls.

## 7. Configuration and staging observations

- `.env.example` contains local placeholders; OIDC authority/audience and secret-vault encryption key are empty by default.
- `docker-compose.yml` sets `ASPNETCORE_ENVIRONMENT=Development` and starts workers and observability services by default.
- PostgreSQL, API, web, admin and monitoring ports bind to loopback by default; retain that restriction behind any tunnel.
- Product artifacts are stored on a Docker volume via a local filesystem adapter. This is not a production object-storage implementation.
- The repository submodule points to `https://github.com/Ravi-kumar532/terraform-iac.git`. The separately uploaded Infra compliance review refers to `ADO-Rk/terraform-iac`; that is a different repository and was not included in this Enginexa audit.

## 8. Owner decisions still required

The following are open in the requirements baseline and must be recorded before the relevant implementation/launch gates:

1. Production identity provider.
2. **Resolved:** free-only MVP approved. Checkout, paid listings, payment providers/webhooks, refunds, payouts and fees remain disabled and out of scope.
3. If paid later: provider, launch countries/currencies, tax, refunds, chargebacks, payout and fee treatment. The previously discussed 0.5% publication fee and 5% commission are assumptions, not approved billing policy.
4. ZIP upload/expanded limits and quarantine retention. Current code defaults are listed above; owner acceptance is still required.
5. Git provider scope and whether private repositories remain deferred (requirements baseline says they do).
6. Launch legal entity/jurisdictions, seller verification, privacy/retention and legal/accounting review.
7. Moderation SLA, verified-review policy, report/takedown process and named support owner.
8. Hosting and public-exposure budget. Staging target remains ₹0; no domain, paid cloud resources or live payments are authorized by this audit.

## 9. Phase 0 completion criteria and next steps

Phase 0 is not complete until:

- Owner decisions above are recorded (or explicitly deferred with a safe launch mode).
- The branch strategy is confirmed; recommended path is to keep this audit branch separate and fast-forward `develop` to `main` only after branch-policy confirmation.
- Runner availability is restored and CI executes real steps on the audited commit.
- P0 gaps are converted into small, ordered implementation increments, each linked to requirement, code, migration, tests and acceptance evidence.

**No application code, infrastructure, secrets, payment settings, deployment settings or production resources were changed by this audit.**
