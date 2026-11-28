# Configuration

The CLI has no configuration file or environment-variable settings. Configure behavior with command-line options:

- `--input`: required path to a CSV file, maximum 10 MiB.
- `--output`: optional new report path. Existing files and symbolic links are refused.
- `--stale-after-days`: integer from 1 to 3650; defaults to 30.
- `--as-of`: optional timezone-aware ISO 8601 timestamp; defaults to the current UTC time.

The report is aggregate-only and the input is read locally.
