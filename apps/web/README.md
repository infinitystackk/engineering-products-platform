# Storefront demo

The Next.js storefront reads published products from the ASP.NET Core Catalogue API. It is a read-only demo surface; authentication, administration, cart, checkout, payments, artifact downloads, and customer accounts are not enabled.

Run the integrated demo from the repository root with:

```sh
make demo-up
```

Open http://localhost:3000. The demo stack starts PostgreSQL, applies the reviewed local migrations in a one-shot SDK container, generates and validates the sample product package, seeds its published catalogue metadata, starts the API, and serves this storefront.

Stop the demo with `make demo-down`. This keeps the PostgreSQL volume. Do not use `docker compose down -v` unless intentionally deleting local data.

For local frontend development, set `PLATFORM_API_URL=http://localhost:8080` and run `npm install && npm run dev`.
