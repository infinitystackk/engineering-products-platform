#!/usr/bin/env python3
"""Check common Dockerfile supply-chain and runtime safety baselines."""
import argparse
import json
import re
import sys
from pathlib import Path

MAX_BYTES = 1024 * 1024


def inspect(path: Path):
    if path.is_symlink() or not path.is_file():
        raise ValueError("Dockerfile must be a regular non-symlink file")
    if path.stat().st_size > MAX_BYTES:
        raise ValueError("Dockerfile exceeds 1 MiB")
    text = path.read_text(encoding="utf-8")
    findings, has_user, has_from = [], False, False
    def add(line, rule, message):
        findings.append({"line": line, "rule": rule, "message": message})
    for number, raw in enumerate(text.splitlines(), 1):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        if re.match(r"(?i)^FROM\s+", line):
            has_from = True
            image = re.sub(r"(?i)^FROM\s+(?:--platform=\S+\s+)?", "", line).split()[0]
            if image.lower().endswith(":latest") or (":" not in image.rsplit("/", 1)[-1] and "@sha256:" not in image):
                add(number, "base-image-pin", "Base image has no explicit version or uses the mutable latest tag")
        if re.match(r"(?i)^USER\s+", line):
            has_user = True
            if re.match(r"(?i)^USER\s+(?:0|root)(?:\s|$)", line):
                add(number, "non-root-user", "Image explicitly selects the root user")
        if re.match(r"(?i)^ADD\s+https?://", line):
            add(number, "remote-add", "Use a verified download step instead of remote ADD")
        if re.search(r"(?i)\b(?:curl|wget)\b[^\n|]*\|\s*(?:sh|bash)\b", line):
            add(number, "pipe-to-shell", "Downloads are piped directly into a shell")
    if not has_from:
        add(1, "missing-from", "No FROM instruction was found")
    if has_from and not has_user:
        add(max(1, len(text.splitlines())), "user-not-set", "No USER instruction; container may run as root")
    return {"finding_count": len(findings), "findings": findings}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dockerfile", type=Path)
    parser.add_argument("--json", action="store_true")
    args = parser.parse_args(argv)
    try:
        result = inspect(args.dockerfile)
    except (OSError, UnicodeError, ValueError) as exc:
        print(f"inspection failed: {exc}", file=sys.stderr)
        return 2
    if args.json:
        print(json.dumps(result, indent=2, sort_keys=True))
    else:
        print(f"{result['finding_count']} baseline finding(s)")
        for finding in result["findings"]:
            print(f"{args.dockerfile}:{finding['line']}: {finding['rule']}: {finding['message']}")
    return 1 if result["finding_count"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
