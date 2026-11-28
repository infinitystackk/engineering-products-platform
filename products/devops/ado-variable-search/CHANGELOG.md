# Changelog

## 1.0.7 — 2026-11-26

- Marked the solution package-validated after extracted package tests, archive/SBOM checks, and the Product Factory verifier passed.
- Preserved all earlier versioned archives and generated fresh v1.0.7 evidence.

## 1.0.6 — 2026-11-26

- Added duplicate pipeline-entry regression coverage and refreshed the release evidence count.
- Preserved the v1.0.5 artifact; package tests are rerun on this version.

## 1.0.5 — 2026-11-26

- Kept the advisory $5.00 USD recommendation inactive and aligned candidate metadata with the Product Factory verifier contract.
- Rebuilt as a new immutable candidate version; v1.0.4 remains preserved.

## 1.0.4 — 2026-11-26

- Added manifest-backed About content and linked it from the DevOps solution page.
- Added exact repository and configured YAML path filters with scan-scope metadata.
- Fixed pagination handling for valid empty pages and safe categorization of HTTP status and timeout errors.
- Fixed Pester discovery and exercised the fixture suite under PowerShell 7.
- Preserved the prior v1.0.3 artifact and checksum.

## 1.0.3 — 2026-11-26

- Included pipeline queue status in matches and documented soft-deleted definition coverage limits.
- Added official REST API and identity setup references.

## 1.0.2 — 2026-11-26

- Hardened configuration and API response handling for absent optional Azure DevOps metadata.
- Made explicit false CLI switches override configuration values.

## 1.0.1 — 2026-11-26

- Added fixture coverage for throttling retries, paginated pipeline/variable-group discovery, CSV/JSON report safety, and YAML group associations.
- Kept execution and package-test evidence `NOT_VERIFIED` until the PowerShell CI workflow runs.

## 1.0.0 — 2026-11-26

- Initial read-only PowerShell CLI for accessible projects, build definitions, variable groups, exact/pattern variable-name matching and optional pipeline-YAML scanning.
- Added safe JSON/CSV reporting, bounded retries, pagination, permission completeness status, configuration schema, fixture tests and CI validation.
- Pester execution and external Azure DevOps integration remain unverified in the current implementation environment.
