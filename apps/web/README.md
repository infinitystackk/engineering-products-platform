# User Portal

This independently deployable Next.js application is the platform's User Portal. It contains the public storefront and catalogue entry points, customer account experience, and tenant engineering workspace console. The Admin Portal will be a separate application introduced by Prompt 10.

## Capabilities

- Public landing page, product catalogue entry point and engineering portfolio.
- Account registration, login, logout and current-session display through the existing identity API.
- Profile display-name updates, persisted by the API and audit logged.
- Vendor onboarding request and persisted request-status view. A request is not a vendor role grant; a moderator must review it.
- Tenant-scoped project and environment context through the existing workspace API.
- Accessible loading, signed-out, validation/error and empty states, plus responsive light/dark account themes.

The browser talks to same-origin allowlisted BFF routes under `/api/identity/*` and `/api/workspaces/*`. These forward the HTTP-only session cookie to the API and do not expose API credentials to the browser.

## Deployment boundary

The User Portal is built independently from the API using this directory's multi-stage `Dockerfile`. It runs as the `web` service in `docker-compose.yml` and receives the backend address through runtime `PLATFORM_API_URL`.

Build and run it independently:

```sh
docker build -t engineering-products-user-portal -f apps/web/Dockerfile apps/web
docker run --rm -p 3000:3000 -e PLATFORM_API_URL=http://host.docker.internal:8080 engineering-products-user-portal
```

For the integrated local stack, configure `.env` from `.env.example` and run from the repository root:

```sh
make demo-up
```

Open http://localhost:3000. Stop with `make demo-down`; this preserves the PostgreSQL volume.

## Identity and environment limitations

- Password registration/login are supported only by the existing API in Development and Testing. The API deliberately returns 503 for those local-password routes in Production until a production OIDC provider and account-provisioning flow are configured.
- Session cookies are HTTP-only, SameSite Strict and scoped to `/api`; the browser never stores the session token in local storage.
- Profile and vendor-onboarding APIs derive user and tenant IDs from authenticated claims. The client cannot assign roles.
- Vendor onboarding is persisted as a shared approval request with status `pending`; it does not grant vendor access. Admin review is part of Prompt 10.
- This is a local/demo-ready portal foundation, not a claim of production identity readiness. Production OIDC, verification/recovery, session revocation and broader membership/RBAC are tracked under Prompt 17.

## Verification

Prompt 09 PR #18 CI on its implementation head passed:
- Frontend: TypeScript typecheck, production build and 8 Playwright tests — [run 42365165804](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165804).
- API and integration: clean PostgreSQL migrations, 75 API tests, API container smoke, integrated Compose smoke and worker validation — [run 42365165817](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165817).

These runs verify the implementation commit before the final documentation-only ledger updates; rerun CI on the final PR head before merge.
