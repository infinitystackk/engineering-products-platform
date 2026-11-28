# Product Development Workflow

## Available vertical slice

The API builds only the repository-owned `products/product-factory/issue-triage-cli` template. It copies a fixed allowlist into a unique temporary tenant directory, runs `python3 -I -B -m unittest discover -s tests -p test_*.py -v` without a shell and with a cleared environment, and stops after 30 seconds. A failing test prevents package and draft creation. A passing build creates a deterministic-timestamp ZIP, applies the existing Product Manifest and archive inspection rules, computes SHA-256 and persists a Draft. Its listing price is fixed at 500 USD minor units.

The template handles issue CSV exports locally and has its own four unit tests and customer documentation. It is a general utility product; its code is not automatically derived from a research opportunity. The runner is not an OS sandbox and must not run arbitrary repositories, generated source, install commands, or dependencies.

## Release gates missing

No independent security/dependency scan, SBOM, provenance attestation, compatibility matrix, approval decision, catalogue integration, version replacement policy, or publication action is implemented. A tenant administrator may submit a test-passing draft into a private pending-approval state after the platform revalidates its manifest, checksum and archive. This does not mean that security review or approval has passed. Security scan status is reported as not run. Do not label a draft as release-ready.

