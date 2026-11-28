# Troubleshooting

- **Missing columns:** export the seven required CSV headers listed in `USAGE.md`.
- **Invalid timestamp:** include an explicit UTC offset, for example `2026-11-25T12:30:00Z`.
- **Invalid state or comment count:** use `open` or `closed`, and a non-negative integer comment count.
- **Output already exists:** choose a new report filename; this tool intentionally will not overwrite files.
- **Input rejected as too large:** split the export into smaller CSV files (each at most 10 MiB).

Validation errors exit with code 2 and write a concise message to standard error. Successful runs exit with code 0.
