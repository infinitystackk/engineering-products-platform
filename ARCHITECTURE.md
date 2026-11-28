# Platform Architecture

## Current shape

The application is a modular monolith: Next.js storefront/console, ASP.NET Core API, PostgreSQL persistence, and a separate Product Factory worker. Modules share one EF Core `PlatformDbContext`; the schema namespaces are `catalogue`, `product_registry`, `platform_identity`, `platform_workspace`, `product_factory`, and `commerce`. Keep module boundaries explicit and do not split services without evidence.

The API owns validation, authorization, product lifecycle transitions, persistence, and audit records. The Next.js server routes act as same-origin allowlisted proxies and forward the HTTP-only session cookie. The worker currently performs deterministic template packaging and Development-only registration; it is not a durable general-purpose job runner.

## Security and data boundaries

- Identity claims provide user, tenant, and tenant role. Workspace and owner endpoints derive tenant scope from those claims and do not accept a client-selected tenant.
- Product records created by tenant administrators carry owner tenant/user IDs. Existing global seed records retain null owner IDs for backwards compatibility.
- Package uploads are streamed through bounded inspection, ZIP path/link/size checks, and SHA-256 validation before writing to the configured private upload root. Uploaded code is never executed.
- Artifact download and publication resolve only safe relative references beneath configured roots and verify SHA-256. Clients receive a filename, never a host path.
- Owner multipart upload uses an antiforgery request token in addition to same-site HTTP-only session cookies.
- Reviewer and publisher allowlists default to empty. Approval and publication are distinct, and both fail closed without archive, malware, test, and package-integrity evidence.
- Local simulated checkout is Development-only. No payment provider or production identity provider is configured.

## Storage and integrations

PostgreSQL is the only platform database adapter. Demo Compose uses one `db` service/database for API and worker. `artifacts/demo` and `artifacts/delivery-products` are read-only in the demo API; `artifacts/uploads` is a local writable owner-upload mount. This is not production object storage, replication, signed delivery, or backup.

Most planned external integrations are not implemented. See [INTEGRATION_MATRIX.md](INTEGRATION_MATRIX.md). No credentials are embedded in source or product build environments.

## Main request flow

```text
Browser -> Next.js same-origin route -> ASP.NET API -> PostgreSQL
                                  API -> private artifact root (inspect/hash/authorized stream)
Product Factory worker -> PostgreSQL + bounded local artifact output
```

The architecture overview and module boundary notes are in `docs/architecture/` and `services/api/docs/module-boundaries.md`.
