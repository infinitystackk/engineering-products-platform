# Identity, OIDC and RBAC implementation blueprint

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

## Current implementation candidate (feature branch; not yet integrated)

The shared-platform foundation branch composes local Development/Testing sessions with the existing external bearer-token validation:

- External bearer tokens continue to use configured Authentication:Authority and Authentication:Audience, with issuer, audience, signature, lifetime and role validation.
- Development/Testing registration and login use ASP.NET password hashing and a short-lived HttpOnly cookie. Production registration/login routes return 503; they are not a production password identity system.
- The cookie uses SameSite=Strict, HttpOnly and a secure flag outside Development. The authentication selector gives an explicit Authorization bearer header precedence over the cookie.
- Local session signing is registered only in Development/Testing and uses an ephemeral key unless Authentication:Jwt:SigningKey is configured. Production does not register the local session scheme.
- Tenant and project workspace APIs scope reads and writes using the validated tenant_id claim and tenant ownership predicates. Client-supplied tenant IDs are not accepted as the authorization source.
- The current account model associates one user with one tenant and a single tenant role. Multi-organization membership, role assignment workflows, refresh/revocation and OIDC user provisioning remain future work.

The local password flow is not enabled in Production. A production deployment still requires a real OIDC authority, API audience, role-claim mapping and authorized role provisioning. The tenant-admin role created by self-registration is scoped only to the newly created tenant; it is not a platform administrator role.
