# Configuration

The CLI has no environment-variable configuration and does not read secrets.

| Option | Default | Accepted range | Meaning |
|---|---:|---:|---|
| `--threshold` | `3.5` | 1 to 20 | Modified-Z threshold for robust outlier detection |
| `--window-minutes` | `5` | 1 to 1440 | Maximum gap between adjacent anomalies in one incident group |
| `--output` | stdout | New file path | JSON report destination; existing paths are rejected |

Safety limits: regular non-symlink input file, 50 MiB maximum input, 100,000 rows, finite values, timezone-aware timestamps. No provider credentials, model endpoint, network egress, shell command, or remediation hook is supported.

For exported metrics, normalize timestamps to UTC and preserve stable service and metric identifiers. Avoid including sensitive customer information in labels or filenames.
