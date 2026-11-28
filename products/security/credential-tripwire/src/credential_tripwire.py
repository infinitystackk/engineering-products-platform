#!/usr/bin/env python3
"""Offline, read-only scan for likely credentials in a source tree."""
import argparse
import json
import os
import re
import stat
import sys
from pathlib import Path

MAX_FILE = 2 * 1024 * 1024
MAX_FILES = 20_000
SKIP_DIRS = {".git", ".hg", ".svn", "node_modules", ".venv", "venv", "dist", "build"}
PATTERNS = [
    ("private-key", re.compile(r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----")),
    ("aws-access-key", re.compile(r"\bAKIA[0-9A-Z]{16}\b")),
    ("github-token", re.compile(r"\bgh[pousr]_[A-Za-z0-9]{30,}\b")),
    ("generic-assignment", re.compile(r"(?i)\b(?:api[_-]?key|secret|password|token)\s*[:=]\s*['\"]?([A-Za-z0-9_./+=-]{16,})")),
]


def scan(root: Path):
    if root.is_symlink() or not root.is_dir():
        raise ValueError("scan root must be a real directory, not a symlink")
    findings, count, skipped = [], 0, 0
    def raise_walk_error(error):
        raise error
    for current, dirs, files in os.walk(root, followlinks=False, onerror=raise_walk_error):
        dirs[:] = sorted(d for d in dirs if d not in SKIP_DIRS and not (Path(current) / d).is_symlink())
        for name in sorted(files):
            path = Path(current) / name
            if path.is_symlink():
                continue
            count += 1
            if count > MAX_FILES:
                raise ValueError("scan exceeded the 20000-file limit")
            try:
                flags = os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0)
                descriptor = os.open(path, flags)
                with os.fdopen(descriptor, "rb") as source:
                    info = os.fstat(source.fileno())
                    if not stat.S_ISREG(info.st_mode) or info.st_size > MAX_FILE:
                        skipped += 1
                        continue
                    data = source.read(MAX_FILE + 1)
                if len(data) > MAX_FILE:
                    skipped += 1
                    continue
            except OSError:
                skipped += 1
                continue
            if b"\x00" in data:
                skipped += 1
                continue
            text = data.decode("utf-8", errors="replace")
            for line_no, line in enumerate(text.splitlines(), 1):
                for kind, pattern in PATTERNS:
                    if pattern.search(line):
                        findings.append({"path": path.relative_to(root).as_posix(), "line": line_no, "kind": kind, "value": "[REDACTED]"})
                        break
    return {"files_scanned": count - skipped, "skipped_count": skipped, "finding_count": len(findings), "findings": findings}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("path", type=Path, help="repository or source directory")
    parser.add_argument("--json", action="store_true", help="emit machine-readable JSON")
    args = parser.parse_args(argv)
    try:
        report = scan(args.path)
    except (OSError, ValueError) as exc:
        print(f"scan failed: {exc}", file=sys.stderr)
        return 2
    if args.json:
        print(json.dumps(report, indent=2, sort_keys=True))
    else:
        print(f"Scanned {report['files_scanned']} files; skipped {report['skipped_count']}; {report['finding_count']} likely credential(s).")
        for item in report["findings"]:
            print(f"{item['path']}:{item['line']}: {item['kind']} {item['value']}")
    if report["skipped_count"]:
        print("scan incomplete because one or more files could not be inspected", file=sys.stderr)
        return 2
    return 1 if report["finding_count"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
