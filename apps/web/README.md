# Engineering Products Platform web app

The Next.js app reads published products from the ASP.NET Core Catalogue API. It includes a Development-only account flow, tenant workspace, engineering console and a Product Factory research/draft workflow. Local Development includes a clearly labelled simulated checkout, persisted purchase/entitlement records and entitlement-checked artifact downloads; it collects no money. No real payment provider, production checkout/download, product-owner administration or customer payment processing is implemented. Do not treat catalogue prices as a production checkout offer.

Run the integrated demo from the repository root with:

```sh
make demo-up
```

Open http://localhost:3000. The demo stack starts PostgreSQL, applies the reviewed local migrations in a one-shot SDK container, generates and validates the sample product package, seeds its published catalogue metadata, starts the API, and serves this app. The sample cloud foundation is an educational ZIP with architecture, security, deployment and operations documentation; it contains no cloud credentials or executable provisioning scripts.

Stop the demo with `make demo-down`. This keeps the PostgreSQL volume. Do not use `docker compose down -v` unless intentionally deleting local data.

For local frontend development, set `PLATFORM_API_URL=http://localhost:8080` and run `npm install && npm run dev`.


The portfolio presents AI & Data as one product with four solution domains. Its public `/ai-data` page shows domain-level availability only; private candidate metadata and artifacts are withheld until the release has passed review and publication.

The public DevOps portfolio card does not link to private solution details. The legacy `/devops` route redirects to the published catalogue. Candidate metadata and artifacts remain in authenticated owner/reviewer workflows.

`PLATFORM_API_URL` is a server-side runtime setting. Give each deployment its own HTTP(S) origin. Missing or invalid configuration makes the API proxy return service-unavailable responses and leaves the storefront availability messaging active.

Playwright starts a loopback API fixture unless `PLATFORM_API_URL` is supplied. Use `PLAYWRIGHT_OFFLINE_API=1 npm test -- --grep "catalogue and product detail show a clear service error"` to exercise the missing-origin response.
