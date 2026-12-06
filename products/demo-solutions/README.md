# Engineering solution packages v3.0.0

Ten engineering packages ship an operational entry point, the original snapshot checker, distinct acceptance tests, CI examples, manifests and file-level CycloneDX inventories. See [the product matrix and operator guide](OPERATIONS.md) for configuration, verification scope, and limitations.

## Build and verify

Run from the repository root with Python 3.10 or newer. Set `EPP_TERRAFORM` and `EPP_HELM` to reviewed binaries where those tools are outside your PATH.

```sh
python3 products/demo-solutions/build.py /absolute/path/to/delivery
(cd /absolute/path/to/delivery && shasum -a 256 -c SHA256SUMS)
```

The builder checks deterministic product ZIP bytes and CRC, extracts each archive into a fresh directory, and runs both acceptance suites. The release inventory records package contents, SHA-256, and the operational test result, including any fixture or tool limitation. No cloud accounts are required for the bundled acceptance tests.

## Existing v1.1.0 isolated marketplace preview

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

Open the catalogue, filter by category, inspect a 1.1.0 detail, and use an isolated test account for simulated checkout. Verify the downloaded ZIP against the recorded release hash. Do not point the public tunnel at this preview, publish it through the existing interactive demo, or overwrite an older release.
