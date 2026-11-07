# Admin Portal

The Admin Portal is a separately deployable Next.js application for platform operations and governance. It reuses the shared identity/session API but has a separate app boundary, container, port and allowlisted same-origin BFF.

## Capabilities

- Protected administrator sign-in and server-authorized role context.
- Role-aware navigation for Support Admin, Product Moderator, Finance Admin, Platform Admin and Super Admin.
- Live dashboard counts from PostgreSQL: accounts, tenants, pending vendor applications, published products and suspended accounts.
- Cross-tenant user search/detail, tenant role updates and account suspension for Platform Admin and Super Admin.
- Vendor onboarding review: approve, reject, request changes and suspend approved vendors. Approval grants a separate vendor membership claim without replacing the user's tenant role, so the same account retains its buyer/workspace permissions. Vendor suspension revokes vendor-only access without suspending the whole account; account suspension is a separate control.
- Administrative audit trail and requester notifications.

## Authorization model

The UI is not an authorization boundary. Every API endpoint enforces administrator roles and returns 401/403 when access is absent. External JWTs must carry platform roles in the \`role\` claim. Local Development/Testing sessions can receive a Super Admin role only when the operator explicitly adds that account's user ID to \`PlatformAdmin:BootstrapUserIds\` (environment variable \`PlatformAdmin__BootstrapUserIds\`, comma- or semicolon-separated). No user can grant themselves a platform administrator role from the UI or API. Tenant roles can be assigned only by Platform Admin/Super Admin and are restricted to \`tenant-admin\`, \`vendor\` and \`product-publisher\`.

To bootstrap a local administrator safely:
1. Start the Development stack and register a normal account through the User Portal.
2. Retrieve that account's immutable \`userId\` from its authenticated \`/api/identity/me\` response.
3. Set \`.env\` variable \`PlatformAdmin__BootstrapUserIds=<userId>\` locally (never commit the value), restart the API, and sign in again so a new short-lived session includes the operator-issued role.
4. Remove the bootstrap entry after a durable external identity-provider role assignment is configured.

Account suspension is persisted and checked during JWT validation on subsequent requests. Tenant-role and vendor-membership claims are refreshed from persisted account state on each token validation so approvals, role changes and vendor suspensions take effect on the next request. Administrative changes are audited and vendor decisions create a persisted notification. Self-role changes and self-suspension are denied.

## Run and deploy

The Admin Portal runs independently:

\`\`\`sh
docker build -t engineering-products-admin -f apps/admin/Dockerfile apps/admin
docker run --rm -p 3001:3000 -e PLATFORM_API_URL=http://host.docker.internal:8080 engineering-products-admin
\`\`\`

In the integrated local stack, set \`.env\` from \`.env.example\` and run \`make demo-up\`. Open http://localhost:3001. The service is named \`admin\` and uses \`ADMIN_HOST_PORT\` (default 3001).

## Production boundary

The local password login flow is Development/Testing-only. Production OIDC browser sign-in, email verification/recovery, refresh/revocation, external role provisioning and hardened multi-organization authorization are not claimed as complete; these remain shared identity work in Prompt 17. No payment, finance transaction or payout action is implemented here.
