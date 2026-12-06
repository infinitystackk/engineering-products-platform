# Engineering solution packages v3.0.0

Ten engineering packages ship an operational entry point, the original snapshot checker, distinct acceptance tests, CI examples, manifests and file-level CycloneDX inventories. See [the product matrix and operator guide](OPERATIONS.md) for configuration, verification scope, and limitations.

## Build and verify

Run from the repository root with Python 3.10 or newer. Set `EPP_TERRAFORM` and `EPP_HELM` to reviewed binaries where those tools are outside your PATH.

```sh
python3 products/demo-solutions/build.py /absolute/path/to/delivery
(cd /absolute/path/to/delivery && shasum -a 256 -c SHA256SUMS)
```

The builder checks deterministic product ZIP bytes and CRC, extracts each archive into a fresh directory, and runs both acceptance suites. The release inventory records package contents, SHA-256, and the operational test result, including any fixture or tool limitation. No cloud accounts are required for the bundled acceptance tests.

## Isolated v3.0.0 customer acceptance

Use a fresh loopback-only PostgreSQL 16 cluster in a private directory named `epp-package-preview.*`. Initialize as `package_preview`, use a private Unix socket inside that directory, create `marketplace_package_preview`, and create a `.package-preview` marker there. Apply the existing schema migration only to that database. The seeder refuses a nonempty catalogue and cannot connect to a remote database.

```sh
export ConnectionStrings__Postgres="Host=$PREVIEW_DIR;Port=$DB_PORT;Database=marketplace_package_preview;Username=package_preview"
dotnet "$API_DLL" --migrate-database
python3 products/demo-solutions/seed-preview.py "$PREVIEW_DIR" "$DELIVERY_DIR"
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:62787 \
  ProductRegistry__ArtifactsPath="$PREVIEW_DIR/packages" Commerce__StripeSandbox__Enabled=false \
  dotnet "$API_DLL"
```

In a separate shell from `apps/web`, run `npm ci` and `npm run build`, then start on a free loopback port:

```sh
PLATFORM_API_URL=http://127.0.0.1:62787 MARKETPLACE_LOCAL_DEMO=true MARKETPLACE_SANDBOX_ENABLED=false \
  npm run start -- --hostname 127.0.0.1 --port 62788
```

Record the API port in `$PREVIEW_DIR/api-port` and use a dedicated `ProductRegistry__UploadArtifactsPath` inside the private preview directory. Run the HTTP acceptance against the exact bound API address:

```sh
python3 products/demo-solutions/verify-customer.py "http://127.0.0.1:62787" "$PREVIEW_DIR" "$DELIVERY_DIR"
```

The verifier registers isolated test tenants, verifies catalogue release metadata, checks out and downloads all ten packages with simulated payments, and verifies the seller upload and submission path. It rejects cross-account downloads, duplicate orders, archive traversal and public visibility of the pending draft. The verifier creates test accounts, orders and a draft, so start from a fresh local database. Stop the dedicated API/storefront processes and PostgreSQL cluster after testing. Do not attach the public tunnel to this preview.

For the browser layer, record the isolated Next.js port in `$PREVIEW_DIR/web-port`, install the pinned Playwright Chromium runtime, and run:

```sh
node apps/web/scripts/verify-local-commerce.mjs "http://127.0.0.1:62788" "$PREVIEW_DIR" "$DELIVERY_DIR/inventory.json"
```

The Playwright verifier uses the real storefront controls and same-origin API. It is intended for a fresh loopback preview only. It covers buyer registration, sign-out and sign-in, simulated checkout and download verification. The separate HTTP verifier covers seller submission and isolation. The Development simulation is disabled in Production. Do not enable Development settings on a public production host.

### Hosted simulated checkout

Use a dedicated `marketplace-preview-*` namespace with a separate database, signing key, private artifact storage account, Key Vault configuration, and restricted workload identity. Protect the preview host with the organization's access policy and terminate TLS at ingress. Use `preview.enabled=true` and `preview.artifactStorageAccount` in that isolated Helm release. The API requires both the `MarketplacePreview` environment and `Commerce__HostedPreview__Enabled=true`. Stripe stays disabled. The existing authorization, entitlement and artifact checks apply. Do not point preview configuration at production data or enable it on the existing live demo.

The existing `Azure AKS production release` workflow's `deploy-aks` uses the `marketplace` namespace and does not consume preview values. Do not use it as a preview deployer. A maintainer must first approve a separate namespace, database, private artifact account, preview hostname, registry digests and runner access. Review a separate deployment operation before executing it. For an authorized production deployment from protected main, the existing manual workflow offers `verify-aks-runner`, `verify-aks-network`, and `verify-aks-images` with `migration_reviewed=false`. Migration and deploy require separate review. The public verification operation is `verify-aks-external` after the deployment and HTTPS are ready.
