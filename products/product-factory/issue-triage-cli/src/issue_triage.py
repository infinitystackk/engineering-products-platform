#!/usr/bin/env python3
"""Summarize a GitHub issues CSV export without network access."""

import argparse
import csv
import json
import os
import stat
import sys
from collections import Counter
from datetime import datetime, timedelta, timezone
from pathlib import Path

REQUIRED_COLUMNS = {"number", "title", "state", "labels", "created_at", "updated_at", "comments"}
MAX_INPUT_BYTES = 10 * 1024 * 1024
MAX_ROWS = 100_000
MAX_LABELS = 20


class InputError(ValueError):
    pass


def parse_timestamp(value: str, field: str) -> datetime:
    try:
        parsed = datetime.fromisoformat(value.replace("Z", "+00:00"))
    except ValueError as error:
        raise InputError(f"{field} must be an ISO 8601 timestamp") from error
    if parsed.tzinfo is None or parsed.utcoffset() is None:
        raise InputError(f"{field} must include a UTC offset")
    return parsed.astimezone(timezone.utc)


def analyze(path: Path, stale_after_days: int, as_of: datetime) -> dict:
    if path.is_symlink():
        raise InputError("symbolic-link input is not allowed")
    try:
        metadata = path.stat()
    except OSError as error:
        raise InputError("input file cannot be read") from error
    if not stat.S_ISREG(metadata.st_mode):
        raise InputError("input must be a regular file")
    if metadata.st_size > MAX_INPUT_BYTES:
        raise InputError("input exceeds the 10 MiB limit")

    labels = Counter()
    total = opened = closed = stale = 0
    cutoff = as_of - timedelta(days=stale_after_days)
    try:
        with path.open("r", encoding="utf-8-sig", newline="") as source:
            reader = csv.DictReader(source)
            fields = set(reader.fieldnames or [])
            missing = REQUIRED_COLUMNS - fields
            if missing:
                raise InputError("missing required columns: " + ", ".join(sorted(missing)))
            for row in reader:
                total += 1
                if total > MAX_ROWS:
                    raise InputError("input exceeds the 100000-row limit")
                state = (row.get("state") or "").strip().lower()
                if state not in {"open", "closed"}:
                    raise InputError(f"row {total + 1}: state must be open or closed")
                comments_text = (row.get("comments") or "").strip()
                if not comments_text.isdigit():
                    raise InputError(f"row {total + 1}: comments must be a non-negative integer")
                updated = parse_timestamp((row.get("updated_at") or "").strip(), f"row {total + 1} updated_at")
                parse_timestamp((row.get("created_at") or "").strip(), f"row {total + 1} created_at")
                row_labels = (row.get("labels") or "").split(";")
                labels.update(label.strip() for label in row_labels if label.strip())
                if state == "open":
                    opened += 1
                    stale += int(updated < cutoff)
                else:
                    closed += 1
    except UnicodeDecodeError as error:
        raise InputError("input must be UTF-8 encoded") from error
    except OSError as error:
        raise InputError("input file could not be read") from error

    return {
        "generated_at_utc": as_of.isoformat().replace("+00:00", "Z"),
        "input_rows": total,
        "open_issues": opened,
        "closed_issues": closed,
        "stale_open_issues": stale,
        "stale_after_days": stale_after_days,
        "top_labels": [{"label": name, "count": count} for name, count in sorted(labels.items(), key=lambda item: (-item[1], item[0].casefold()))[:MAX_LABELS]],
    }


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", required=True, type=Path, help="GitHub issues CSV export")
    parser.add_argument("--output", type=Path, help="new JSON report path; existing files are not overwritten")
    parser.add_argument("--stale-after-days", type=int, default=30)
    parser.add_argument("--as-of", help="timezone-aware ISO timestamp for reproducible reports")
    args = parser.parse_args(argv)

    if not 1 <= args.stale_after_days <= 3650:
        parser.error("--stale-after-days must be between 1 and 3650")
    as_of = parse_timestamp(args.as_of, "--as-of") if args.as_of else datetime.now(timezone.utc)
    try:
        report = analyze(args.input, args.stale_after_days, as_of)
        serialized = json.dumps(report, indent=2, sort_keys=True) + "\n"
        if args.output:
            if args.output.is_symlink() or args.output.exists():
                raise InputError("output path already exists or is a symbolic link")
            flags = os.O_WRONLY | os.O_CREAT | os.O_EXCL
            descriptor = os.open(args.output, flags, 0o600)
            with os.fdopen(descriptor, "w", encoding="utf-8", newline="\n") as output:
                output.write(serialized)
        else:
            sys.stdout.write(serialized)
        return 0
    except InputError as error:
        print(str(error), file=sys.stderr)
        return 2
    except OSError as error:
        print(f"file operation failed: {error.__class__.__name__}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
