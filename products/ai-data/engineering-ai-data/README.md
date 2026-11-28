# Engineering AI & Data

Versioned product package with a verified offline AIOps signal-analysis CLI candidate. It detects outlier observations in exported metric CSV, groups nearby anomalies into incidents, and emits low-confidence, evidence-linked investigation leads as JSON.

This release is a portable CLI candidate, **not a complete AI & Data platform**. It has no cloud SDKs, collectors, hosted service, Kubernetes/Helm deployment, model training, LLM provider, remediation executor, or DataOps implementation. Domain maturity is recorded in `PRODUCT.json`; only `aiops.signal-analyzer` is implemented in this package version. AWS/Azure/GCP labels mean the CSV input can be exported from systems in those clouds; they do not indicate native cloud integrations.

## Quick start

Requires Python 3.9+ and no third-party packages. See [INSTALLATION.md](INSTALLATION.md), [CONFIGURATION.md](CONFIGURATION.md), and [USAGE.md](USAGE.md).

```sh
python3 src/aiops_signal_analyzer.py examples/metrics.csv --output incident-report.json
python3 -m unittest discover -s tests -v
```

The CLI runs locally or as a CI job. It reads only the named CSV and writes JSON. It does not send alerts or perform remediation. For method and operating limits, read [architecture](docs/architecture.md) and the [operations runbook](docs/operations-runbook.md).

## Product architecture

The eventual product contains four solution domains: AIOps, MLOps, LLMOps, and DataOps. The machine-readable solution catalogue lives in `PRODUCT.json`; its maturity values are intentionally domain-specific. See [solution catalogue and roadmap](docs/solution-catalogue.md).

This candidate follows the repository's independent product package layout: manifest, version, entrypoint, tests, examples, security guidance, preview, release notes, extracted-archive smoke verification, SHA-256 inventory, and an SPDX 2.3 source-file SBOM. The SBOM does not claim to inventory the host OS/runtime, and it is not a malware scan. The product has not been published. A package registered in the Development marketplace remains private and pending review; it is not a public listing.
