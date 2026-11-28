# Installation

## Requirements

- Python 3.9 or newer.
- Linux, macOS, or Windows with a shell.
- No cloud account, credentials, external service, or third-party Python dependency.

Extract the versioned ZIP and run the entrypoint from the extracted package directory:

```sh
python3 src/aiops_signal_analyzer.py examples/metrics.csv --output incident-report.json
python3 -m unittest discover -s tests -v
```

On Windows, use `py -3` instead of `python3` if needed. Exit codes: `0` report written, `2` input/configuration/IO error. An empty incident list is a successful analysis result, not proof that the system is healthy.

## CI use

The repository includes a path-filtered GitHub Actions workflow and an Azure DevOps pipeline at `azure-pipelines.yml`. Both run package tests and the repository's extracted ZIP, smoke, metadata and checksum verification workflow. The Azure pipeline retains a CI artifact for review; it does not publish a marketplace product. Treat generated reports as untrusted diagnostic data and review before attaching them to incident records.

## Cloud deployments

No cloud deployment is required or provided. Any cloud can export metric samples to the documented CSV contract, but AWS, Azure, and Google Cloud collectors, identity bindings, IaC, Helm charts, cloud-specific alerting, and managed-service integration are not part of this candidate.
