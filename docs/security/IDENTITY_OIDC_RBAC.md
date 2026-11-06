# Identity, OIDC and RBAC implementation blueprint

## Current development implementation — 2026-11-07

The API now contains a local Development-only account flow backed by PostgreSQL: registration creates an isolated tenant and its first tenant-admin, passwords use ASP.NET Core's vetted password hasher, and a short-lived signed session is set in an HTTP-only `SameSite=Strict` cookie. `GET /api/identity/me` and `GET /api/identity/tenant` require a validated session; account attempts are rate-limited and security-sensitive outcomes are recorded in the append-only application audit table. The web app calls these endpoints through a same-origin Next.js route and does not store passwords or tokens in localStorage.

Development without `Authentication:Jwt:SigningKey` creates a cryptographically random process-local key; sessions stop working after an API restart. Outside Development the API fails closed unless a >=32-byte signing key is supplied from a secret store. The current password registration/login endpoints are a local development capability, not a production identity integration. OIDC/SSO, email verification, password recovery, MFA, invitations, tenant switching, session revocation and a production IdP remain unimplemented. Do not expose this account flow publicly until production OIDC and related account controls are complete.

The current tenant role set is deliberately narrow: self-registration creates only a `tenant-admin` within the newly created tenant. It grants no platform-wide privilege. Protected product operations must still derive and enforce `tenant_id` from the validated session server-side.

## Security posture
The current API exposes only service information, health probes and published catalogue reads. There is no customer identity, tenant context or protected write API yet. Do not represent the demo as authenticated or multi-tenant.

## OIDC contract
- Use an external OIDC identity provider; the platform stores provider subject identifiers, not passwords.
- Authorization Code + PKCE for browser clients. Validate issuer, audience, signature, expiry, not-before, nonce and state.
- APIs validate bearer tokens using provider metadata/JWKS with issuer and audience pinned by environment configuration.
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
Use environment-specific settings:
- Authentication:Oidc:Authority
- Authentication:Oidc:Audience
- Authentication:Oidc:RequireHttpsMetadata
- Authentication:Oidc:AllowedClockSkewSeconds
No default production authority, client secret or tenant ID is committed. Fail closed when a protected route is enabled without valid OIDC configuration.

## Delivery gates
1. Add OIDC middleware and token validation.
2. Add membership and scoped-role persistence.
3. Add authorization policies for each use case.
4. Add tenant filters/constraints and negative isolation tests.
5. Add audit events and security test coverage.
6. Configure a real test IdP and redirect URIs only after owner supplies issuer/client registration details.
