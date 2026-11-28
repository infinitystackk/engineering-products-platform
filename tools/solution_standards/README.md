# Shared solution acceptance framework

`validate.py` extends the existing `PRODUCT.json` solution contract. It preserves solution schema v1 and emits reports against [`acceptance-report.v1.schema.json`](../../shared/schemas/acceptance-report.v1.schema.json). The reusable checks live in `checks/`; there is one standards runner used by package delivery and source assessments.

## Checks

- **Identity and secrets:** statically inspects applicable GitHub Actions/Azure Pipelines, trust/IAM policy and identity files for broad permissions, wildcard trust, long-lived credentials and literal secret patterns. OIDC provider login is always `NOT_VERIFIED` without an authorized provider test.
- **Infrastructure:** checks Terraform/provider constraints, backend-specific state encryption/locking declarations, exposed defaults and file syntax. Ruby/Psych parses YAML when installed. Reports include Terraform, TFLint, Checkov, Helm and Prometheus validator availability/version; this implementation does not run provider initialization or cloud operations, and records missing/unexecuted validation as `NOT_VERIFIED`.
- **Pipelines:** parses YAML, inspects GitHub permissions and action pinning, requires real script/run steps, flags placeholder success, records triggers and deployment recovery, and leaves remote runs/environment approvals `NOT_VERIFIED`.
- **Observability:** validates Grafana JSON and compares dashboard metric expressions with any supplied metric inventory. YAML syntax alone does not validate Prometheus rules; no static asset proves live scrape, alert delivery or instrumentation.
- **Security:** scans bounded package text for credential and key patterns, unsafe shell/container defaults and world-writable files. A `.standards-exceptions.json` entry needs a technical justification and remains visible as a warning with configurable severity.
- **Archive and SBOM:** enforces CRC, path/root, duplicate, link/special-file, permission, member-count and expanded-size limits. SPDX 2.3 file hashes must exactly match archive members; the package digest and SBOM digest must appear in `SHA256SUMS`.
- **Malware:** uses `clamscan` or `clamdscan` only when actually installed. Clean is reported only on scanner exit 0; detection is `FAILED`, timeout/error is `NOT_VERIFIED`, and absence is `NOT_SCANNED`. On detection, package delivery retains the original versioned artifact and copies it to a collision-safe private quarantine directory; the failed report prevents Product Factory registration.
- **Clean package execution:** the maintained package builder extracts archives to a temporary directory, creates a fresh Python virtual environment, resolves declared requirements offline, and runs maintained test/smoke commands with timeouts and POSIX CPU/file-size/core limits. This is not an OS or network sandbox; tests are subprocesses and network restrictions are not claimed.

Each result includes rule ID, severity, status, file, explanation, recommended action and verification type. `NOT_APPLICABLE` results carry a technical reason. `PASSED` means the stated static/local check passed; external provider behavior is not inferred from configuration files. Any `FAILED` check makes the report `REJECTED`; unavailable checks remain explicit and produce `PARTIAL`.

## Commands

Run the framework tests:

```sh
python3 -m unittest discover -s tools/solution_standards/tests -v
```

Run the complete private delivery workflow (all six existing products, extracted tests/smokes, checksums, SBOMs and reports):

```sh
python3 products/package_delivery.py
```

Assess a source tree without claiming package execution:

```sh
python3 tools/solution_standards/validate.py \
  --package-root infrastructure/terraform \
  --repository-root . \
  --product-id multi-cloud-infrastructure \
  --report /tmp/multi-cloud-infrastructure-acceptance.json
```

The report includes installed tool availability/version, package identity/version, checksum/SBOM results when applicable, all checks, applicability reasons, passed/failed/warning lists, external checks not verified and overall status. Tool versions are discovered locally; they do not imply that the tool validated an asset unless the corresponding check says so.

## Known limits

The framework is reusable across products but its rule coverage is not yet enterprise-complete. It does not implement Kubernetes/Helm schema validation, AWS/Azure/GCP trust-policy semantics beyond static patterns, Azure RBAC or GCP role expansion, Terraform policy/IaC provider validation in this environment, dependency vulnerability scans/SBOM runtime closure, Prometheus rule evaluation, instrumentation discovery, clean-install OS/network isolation, CI remote-run queries, provenance attestation, or an installed malware scanner. Do not turn those into successful checks by adding filenames; implement an adapter and evidence first.

The solution and report validators intentionally support the tested JSON Schema subset; they are not general-purpose JSON Schema implementations.
