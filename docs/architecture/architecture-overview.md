# Architecture Overview

## System shape
The initial system is a modular monolith with a separately operated Product Factory worker. The storefront and admin experience call the platform API. The API owns business workflows and PostgreSQL persistence. Product artifacts are stored in private object storage behind entitlement-checked download authorization.

## Logical modules
- Identity: users, sessions, roles, and authorization.
- Catalogue: categories, product listings, search, and product details.
- Product Registry: product metadata, versions, manifests, and artifact references.
- Orders: checkout lifecycle and purchase history.
- Payments: provider abstraction, sandbox checkout, signed webhooks, and idempotency.
- Entitlements: purchase-derived access rights.
- Downloads: authorization, short-lived delivery URLs, and audit events.
- Administration: controlled management operations and audit trail.

## Dependency direction
Transport/API endpoints depend on application use cases. Application logic depends on domain contracts and abstractions. Infrastructure implements persistence, external providers, and storage interfaces. Domain logic must not depend on ASP.NET Core, Entity Framework Core, or provider SDKs.

## Product Factory boundary
The Product Factory discovers product manifests, validates schemas, runs allowlisted toolchains in isolated environments, scans and tests outputs, packages versioned ZIP files, extracts and smoke-tests packages, and emits checksums, SBOMs, and reports. It must not receive production credentials.

## Trust boundaries
- Browser to API: authenticate, validate, rate-limit, and authorize.
- Payment provider to API: verify signatures and process idempotently.
- Product source to factory: treat as untrusted; isolate execution.
- API to artifact storage: private access; authorize before issuing short-lived URLs.
