# AI & Data solution catalogue

Solution discovery metadata is versioned in `../PRODUCT.json` and is consumed by the repository's package verifier. It records domain, version, maturity, cloud compatibility, technologies, deployment model, and entrypoint.

| Domain | Solution | Current maturity | Cloud/deployment support |
|---|---|---|---|
| AIOps | Signal Analyzer | Verified offline CLI candidate | Cloud-neutral CSV export; local CLI or CI job. No cloud adapter. |
| MLOps | None yet | Planned | No implementation |
| LLMOps | None yet | Planned | No implementation |
| DataOps | None yet | Planned | No implementation |

Product roadmap themes are not individually installable solutions and are omitted from the executable list. Do not display planned domains as available integrations.

## Solution maturity definitions

- `planned`: no executable solution is shipped.
- `development-candidate`: code exists but package-level installation, tests, and extracted-archive verification are not all complete.
- `verified-offline-cli-candidate`: install, configuration, execution, tests, and deterministic package verification have been exercised locally; no deployment/support claim is implied.
- `production-ready`: requires supported deployments, security and failure testing, monitoring, operational runbooks, and reviewed release evidence. No solution in this product has this maturity.
