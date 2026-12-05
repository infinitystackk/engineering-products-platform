# Engineering solution packages v1.1.0

Each of the ten current demo listings has an executable, read-only checker, a passing and a rejected example, extracted-package tests, a manifest, a changelog, a CycloneDX inventory, and opt-in GitHub Actions and Azure Pipelines examples. No tool provisions infrastructure, controls a cluster, transfers data to a service, or performs rollback. The workflow examples perform local validation only.

| Product | Accepted input | Rejection fixture |
| --- | --- | --- |
| Release Pipeline Checklist | Matching tested and proposed digests with scan and smoke evidence | Failed smoke test |
| Terraform Plan Review Kit | Complete plan with a permitted create | Replacement |
| Argo CD Sync Runbook | Reviewed Git revision synced and healthy | Out of sync |
| Helm Values Workbook | Digest-pinned Deployment with probes and CPU/memory requests and limits | Non-Deployment |
| Service SLO Alert Playbook | Short and long windows within the reviewed burn threshold | Both windows exceed the threshold |
| Data Freshness Workbook | Recent complete partition | Too few rows |
| Model Evaluation Scorecard | Same dataset and acceptable per-slice scores | Critical slice regression |
| Kubernetes Incident Field Guide | Running and ready Pod within restart budget | Not-ready crash loop |
| Demo Release Review Field Guide | Matching package digests and independent actors | Reviewer and publisher are the same identity |
| Demo Seller Package Validation Kit | Matching digest and regular documentation-only ZIP entries | Wrong ZIP digest |

## Build and verify

Run from the repository root using Python 3.10 or newer:

```sh
python3 products/demo-solutions/build.py /absolute/path/to/delivery
(cd /absolute/path/to/delivery && shasum -a 256 -c SHA256SUMS)
```

The builder compares two builds per product, checks archive CRC, extracts each newly authored archive into a fresh directory, and executes both fixtures from the extracted product. The release inventory records the exact content hashes, version, files and acceptance results. The storefront shows package details only when the live release version and digest match its reviewed metadata. The authoritative download integrity value is the digest in the release metadata, not a filename.

The checks do not authenticate to any service. Obtain snapshots with an already authorized reader, remove secrets before storing them, and never commit raw Terraform plan dumps. A checker pass covers only its supplied data. The package check fixtures do not exercise provider quotas, live APIs, state recovery, application-level security, or end-to-end cloud deployment. The seller ZIP check is intentionally limited to bounded documentation files and does not replace a malware scan.

## Isolated marketplace preview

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
