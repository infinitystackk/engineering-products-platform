# Identity, OIDC and RBAC implementation blueprint

## Current development implementation — 2026-11-07

The API now contains a local Development-only account flow backed by PostgreSQL: registration creates an isolated tenant and its first tenant-admin, passwords use ASP.NET Core's vetted password hasher, and a short-lived signed session is set in an HTTP-only `SameSite=Strict` cookie. `GET /api/identity/me` and `GET /api/identity/tenant` require a validated session; account attempts are rate-limited and security-sensitive outcomes are recorded in the append-only application audit table. The web app calls these endpoints through a same-origin Next.js route and does not store passwords or tokens in localStorage.

Development without `Authentication:Jwt:SigningKey` creates a cryptographically random process-local key; sessions stop working after an API restart. Outside Development the API fails closed unless a >=32-byte signing key is supplied from a secret store. Local password registration/login remains development-only. The API now supports a standards-based OIDC authorization-code sign-in when explicitly configured. A real provider registration and end-to-end provider validation are still required before production use; password recovery, MFA, invitations, tenant switching and session revocation remain unimplemented.

The current tenant role set is deliberately narrow: self-registration creates only a `tenant-admin` within the newly created tenant. It grants no platform-wide privilege. Protected product operations must still derive and enforce `tenant_id` from the validated session server-side.

## Security posture
OIDC is disabled when its settings are absent. When enabled, only exact validated `(issuer, subject)` pairs identify an existing account. New users require an `email_verified=true` claim and get a new tenant with tenant-admin scoped to that tenant. Existing accounts are never linked by matching email. The platform session is issued using the existing short-lived signed HTTP-only `SameSite=Strict` cookie. Logout clears the local platform session and transient OIDC cookie; provider-wide single logout is not implemented.

## OIDC contract
- Use an external OIDC identity provider; the platform stores provider subject identifiers, not passwords.
- Authorization Code + PKCE. ASP.NET Core OIDC middleware validates issuer, audience, signature, expiry, not-before, nonce and state using discovery metadata/JWKS.
- The API exchanges the validated provider identity for its own short-lived platform session; provider tokens are not persisted or returned to the browser.
- Never accept identity, role, tenant or subject headers from a browser as trusted claims.
- Service-to-service access uses workload identity federation/OIDC and narrowly scoped audiences.
- Keep provider secrets and signing material in the provider's secret manager; prefer public client + PKCE where applicable.
- Require HTTPS except explicit local development; rotate keys and support JWKS refresh.

## Authorization model
Roles are scoped, not global:
- PlatformOwner: platform-level configuration and break-glass governance.
- PlatformAdmin: approved platform administration.
- OrganizationOwner / OrganizationAdmin: manage one organization.
- ProjectAdmin: manage one project.
- ProductPublisher: submit/publish product releases after policy approval.
- ProductConsumer: browse and download entitled releases.
- Auditor: read audit evidence only.

Enforce permission checks in application use cases and data access. UI hiding is not authorization. Deny by default. A user can hold different roles in different organizations/projects.

## Tenant isolation
- Resolve tenant/org/project context from validated token claims and server-side membership records.
- Never trust a tenant ID supplied only in route/body/query.
- Every tenant-owned query and write must be scoped by tenant ID.
- Use database constraints and composite indexes to prevent cross-tenant references.
- Background jobs carry a signed/validated tenant context and service identity.
- Add cross-tenant negative tests for list, detail, mutation, export and download paths.

## Audit requirements
Record actor subject, tenant, action, target, correlation ID, timestamp, outcome and reason. Do not log tokens, secrets, payment data or unnecessary personal data. Audit records are append-only for application roles.

## Configuration contract
Configure these environment-specific API settings only after an organization IdP application is approved:

| Setting | Required value |
| --- | --- |
| `Authentication__Oidc__Authority` | Exact HTTPS issuer base that exposes OIDC discovery metadata. No provider or tenant is assumed by this repository. |
| `Authentication__Oidc__ClientId` | Client/application ID registered for the API callback. |
| `Authentication__Oidc__ClientSecret` | Optional only for public PKCE clients; otherwise store as a deployment secret, never in source control. |
| `Authentication__Oidc__CallbackPath` | Optional path; defaults to `/api/identity/oidc/callback`. |
| `Authentication__Oidc__RedirectUri` | Required exact public HTTPS callback URI. Its path must equal `CallbackPath`. |

The API's externally reachable host must be known before completing the IdP registration. Set `Authentication__Oidc__RedirectUri=https://<API_HOST>/api/identity/oidc/callback` (or the configured callback path), then register that exact string as the provider's redirect URI. Require HTTPS, authorization code flow with PKCE, and the `openid`, `profile`, and `email` scopes. The provider must return `sub`, `email`, `email_verified=true`, and `name`. No authority, client ID, tenant ID, secret, or public redirect hostname is committed or guessed. Because the redirect URI is explicitly configured, the OIDC protocol does not depend on proxy-generated host/scheme values.

Start sign-in at `/api/identity/oidc/login`; pass an optional local `returnUrl` path. The API rejects non-local return paths. To test a real provider, provide its approved issuer, client registration, callback host and secret policy, then run browser-based callback, wrong issuer/audience/signature, expired token, missing/unverified email, existing-account collision, logout and tenant authorization tests. The repository tests cover configuration validation and keep the disabled route fail-closed; live IdP integration has not been verified.

## Delivery gates
1. Configure and verify an approved test/production IdP and exact callback URI.
2. Add membership, account recovery, MFA and session revocation controls.
3. Add authorization policies for each product use case.
4. Extend tenant filters/constraints and cross-tenant negative tests.
5. Complete external identity audit and provider logout/session policy review.
