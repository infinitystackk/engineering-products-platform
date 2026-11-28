# Engineering Issue Triage CLI

A read-only Python command-line tool that summarizes a GitHub issues CSV export. It reports open/closed totals, old open issues and frequently used labels without connecting to GitHub or transmitting repository data.

This is a reviewed local product template. It does not claim to have been generated from, or validated by, an individual research result.

## Requirements

- Python 3.9 or newer
- A UTF-8 CSV export with the fields documented in [USAGE.md](USAGE.md)

No third-party Python packages or credentials are required.

## Quick start

```sh
python3 src/issue_triage.py --input issues.csv
```

The report is written to standard output. To save a report, provide a new output path with `--output report.json`; existing files are never overwritten.

See [INSTALLATION.md](INSTALLATION.md), [USAGE.md](USAGE.md), [CONFIGURATION.md](CONFIGURATION.md), [TROUBLESHOOTING.md](TROUBLESHOOTING.md), and [SECURITY.md](SECURITY.md).
