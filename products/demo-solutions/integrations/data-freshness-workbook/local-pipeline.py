"""Load a fresh SQLite metadata snapshot from a CSV export and run the freshness gate."""
import argparse
import csv
import json
from pathlib import Path
import sqlite3
import subprocess
import sys
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("export", type=Path, help="CSV: dataset,partition_id,completed_at,row_count")
    parser.add_argument("policy", type=Path, help="JSON: observedAt and expected inventory")
    args = parser.parse_args()
    try:
        # A failed producer should never be converted into a passing empty observation.
        if args.export.stat().st_size > 8 * 1024 * 1024:
            raise ValueError("Metadata export exceeds 8 MiB")
        config = json.loads(args.policy.read_text())
        with TemporaryDirectory(prefix="partition-pipeline-") as scratch:
            work = Path(scratch)
            database = work / "snapshot.sqlite"
            with sqlite3.connect(database) as connection, args.export.open(newline="") as source:
                rows = csv.DictReader(source)
                if rows.fieldnames != ["dataset", "partition_id", "completed_at", "row_count"]:
                    raise ValueError("Unexpected CSV columns")
                connection.executescript((ROOT / "integrations/partitions.sql").read_text())
                connection.executemany("INSERT INTO partitions VALUES (?, ?, ?, ?)",
                                       ((row["dataset"], row["partition_id"], row["completed_at"],
                                         int(row["row_count"])) for row in rows))
            path = work / "gate.json"
            path.write_text(json.dumps(config | {"database": str(database)}))
            result = subprocess.run([sys.executable, str(ROOT / "operate.py"), str(path)],
                                    capture_output=True, text=True, timeout=30, check=False)
            report = json.loads(result.stdout)
            print(json.dumps({"alert": None if result.returncode == 0 else "partition-freshness", "report": report}))
            return result.returncode
    except (OSError, ValueError, KeyError, TypeError, sqlite3.DatabaseError, subprocess.SubprocessError):
        print(json.dumps({"alert": "partition-pipeline-failure", "report": {"passed": False}}))
        return 1


if __name__ == "__main__":
    sys.exit(main())
