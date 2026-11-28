# Usage

```text
python3 src/issue_triage.py --input issues.csv [--output report.json]
    [--stale-after-days 30] [--as-of 2026-11-25T00:00:00Z]
```

Input columns: `number`, `title`, `state`, `labels`, `created_at`, `updated_at`, `comments`. Timestamps must be ISO 8601 with an explicit UTC offset. Separate multiple labels with semicolons. State must be `open` or `closed`.

The report contains aggregate counts only: total, open, closed, stale-open and the most common labels. It omits issue titles and body text. By default, JSON is printed to standard output. An explicit `--output` path must not already exist. The `--as-of` option makes stale-age calculations repeatable in tests and reviews.
