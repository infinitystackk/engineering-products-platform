"""Validate a CSV snapshot and publish it atomically to a private SQLite destination."""
import argparse
import csv
from datetime import datetime
import json
import os
from pathlib import Path
import sqlite3
import sys
from tempfile import TemporaryDirectory
from time import sleep

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from operate import digest, freshness, read_json, require  # noqa: E402


def execute(source, policy, destination, retries):
    require(1 <= retries <= 5, "Attempts must be between one and five")
    require(not destination.is_symlink() and destination.parent.is_dir()
            and destination.parent.stat().st_mode & 0o077 == 0,
            "Destination must be inside an existing private directory")
    if destination.exists():
        raise ValueError("Snapshot already exists; use a new run identifier")
    require(source.resolve() != destination.resolve(), "Source and destination must differ")
    require(source.stat().st_size <= 8 * 1024 * 1024, "CSV exceeds size limit")
    with TemporaryDirectory(prefix=".freshness-", dir=destination.parent) as scratch:
        staging = Path(scratch) / "snapshot.sqlite"
        for attempt in range(retries):
            try:
                with sqlite3.connect(staging) as database, source.open(newline="", encoding="utf-8") as stream:
                    database.execute("BEGIN IMMEDIATE")
                    rows = csv.DictReader(stream, strict=True)
                    require(rows.fieldnames == ["dataset", "partition_id", "completed_at", "row_count"],
                            "Unexpected CSV schema")
                    database.execute((ROOT / "integrations/partitions.sql").read_text())
                    for row in rows:
                        require(set(row) == set(rows.fieldnames) and all(row.values()), "Malformed partition row")
                        completed = datetime.fromisoformat(row["completed_at"].replace("Z", "+00:00"))
                        require(completed.tzinfo is not None, "Partition timestamps need a timezone")
                        database.execute("INSERT INTO partitions VALUES (?, ?, ?, ?)",
                                         (row["dataset"].strip(), row["partition_id"].strip(),
                                          completed.isoformat(), int(row["row_count"])))
                break
            except sqlite3.OperationalError as error:
                if "locked" not in str(error).lower() or attempt + 1 == retries:
                    raise
                sleep(0.1 * 2 ** attempt)
        report = freshness(policy | {"database": str(staging)})
        snapshot_digest = None
        if report["passed"]:
            snapshot_digest = digest(staging)
            os.link(staging, destination)
        return {"snapshotSha256": snapshot_digest, "alert": None if report["passed"] else "partition-freshness",
                "published": report["passed"], "report": report}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("policy", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--attempts", type=int, default=3)
    args = parser.parse_args()
    os.umask(0o077)
    try:
        result = execute(args.source, read_json(args.policy), args.destination, args.attempts)
    except (ValueError, TypeError, KeyError, OSError, csv.Error, sqlite3.DatabaseError):
        result = {"alert": "partition-pipeline-failure", "published": False, "report": {"passed": False}}
    print(json.dumps(result, sort_keys=True))
    return 0 if result["published"] else 1


if __name__ == "__main__":
    sys.exit(main())
