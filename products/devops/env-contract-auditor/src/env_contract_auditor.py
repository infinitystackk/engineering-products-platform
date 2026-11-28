#!/usr/bin/env python3
"""Audit environment file keys without displaying values."""
import argparse
import json
import re
import stat
import sys
from pathlib import Path

MAX_BYTES = 1024 * 1024
KEY = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")
ASSIGNMENT = re.compile(r"^(?:export\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*=(.*)$")
PLACEHOLDER = re.compile(r"(?i)^(?:change.?me|replace.?me|todo|example|your[_ -].*|<.*>)$")


def read_regular(path):
    if path.is_symlink() or not path.is_file():
        raise ValueError("input must be a regular non-symlink file")
    info = path.stat()
    if not stat.S_ISREG(info.st_mode) or info.st_size > MAX_BYTES:
        raise ValueError("input must be a regular file no larger than 1 MiB")
    return path.read_text(encoding="utf-8")


def audit(env_path, required_path):
    env_text, required_text = read_regular(env_path), read_regular(required_path)
    actual, duplicates = set(), set()
    for number, raw in enumerate(env_text.splitlines(), 1):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        match = ASSIGNMENT.match(line)
        if not match:
            raise ValueError(f"environment file line {number} is not KEY=value syntax")
        name, value = match.groups()
        if name in actual:
            duplicates.add(name)
        actual.add(name)
        normalized = value.strip().strip("\"'").strip()
        if PLACEHOLDER.match(normalized):
            # Store only the key name; never include a value in diagnostics.
            pass
    required = set()
    for number, raw in enumerate(required_text.splitlines(), 1):
        name = raw.strip()
        if not name or name.startswith("#"):
            continue
        if not KEY.fullmatch(name):
            raise ValueError(f"required-key file line {number} has an invalid key")
        required.add(name)
    missing = sorted(required - actual)
    unexpected = sorted(actual - required)
    empty = []
    placeholders = []
    for number, raw in enumerate(env_text.splitlines(), 1):
        match = ASSIGNMENT.match(raw.strip())
        if not match:
            continue
        name, value = match.groups()
        normalized = value.strip().strip("\"'").strip()
        if not normalized:
            empty.append(name)
        elif PLACEHOLDER.match(normalized):
            placeholders.append(name)
    return {"ok": not (missing or unexpected or duplicates or empty or placeholders), "missing_keys": missing,
            "unexpected_keys": unexpected, "duplicate_keys": sorted(duplicates), "empty_keys": sorted(set(empty)),
            "placeholder_keys": sorted(set(placeholders)), "configured_key_count": len(actual), "required_key_count": len(required)}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("environment_file", type=Path)
    parser.add_argument("required_keys_file", type=Path, help="one required variable name per line")
    args = parser.parse_args(argv)
    try:
        result = audit(args.environment_file, args.required_keys_file)
    except (OSError, UnicodeError, ValueError) as exc:
        print(f"audit failed: {exc}", file=sys.stderr)
        return 2
    print(json.dumps(result, indent=2, sort_keys=True))
    return 0 if result["ok"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
