# Operations Runbook

## Local demo startup

Follow [DEPLOYMENT.md](DEPLOYMENT.md). Confirm `make demo-ps` shows the database, migration, seeder, API, and web services. The migration and seeder are finite one-shot jobs; API readiness depends on PostgreSQL.

## Health and diagnosis

- `GET /health/live` checks process liveness only.
- `GET /health/ready` checks PostgreSQL readiness.
- `make demo-logs` follows Compose service logs.
- `make db-ps` inspects the base DB service; use `make demo-ps` for the demo profile.
- Catalogue reads expose published products only. Pending-review/unpublished records will not appear in public search.
- Reviewer access requires a configured `Marketplace:ReviewerUserIds` account. Publishing separately requires `Marketplace:PublisherUserIds`.

## Product release handling

Owner uploads are private, size-limited, ZIP-inspected, and SHA-256 verified. Uploaded code is not executed. Scan status `not-configured` means **not scanned**, never clean. Do not approve or publish until independent scan and test evidence are available. A reviewer can reject with feedback or request changes; owners can submit a `changes-requested` release again. Published product metadata and versions are immutable through the owner API.

## Data safety and recovery

No automated backup, integrity test, restore workflow, or point-in-time recovery is configured. Do not claim recoverability. The base Compose PostgreSQL volume persists across `make demo-down`; `make demo-down` does not delete that volume. Do not use volume deletion as routine cleanup.

Owner artifact files are stored locally under `artifacts/uploads` in demo configuration. Database backups and artifact backups are not coordinated. Preserve both before any manual recovery or migration exercise.

## Known operational limits

No public production environment, external monitoring/alert route, malware scanner, object storage, live payment, or production identity provider is wired. Console telemetry/integrations screens contain illustrative demo data; do not use them for incident response.
