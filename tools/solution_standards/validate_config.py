#!/usr/bin/env python3
"""Validate a product configuration sample with the shared schema subset."""
import argparse
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
from tools.solution_standards.validate import ValidationError, _validate_schema


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--schema", required=True, type=Path)
    parser.add_argument("--configuration", required=True, type=Path)
    args = parser.parse_args(argv)
    try:
        schema = json.loads(args.schema.read_text(encoding="utf-8"))
        config = json.loads(args.configuration.read_text(encoding="utf-8"))
        _validate_schema(config, schema, schema, "$configuration")
    except (OSError, json.JSONDecodeError, KeyError, TypeError, ValidationError) as error:
        print(f"configuration validation failed: {error}", file=sys.stderr)
        return 1
    print(f"configuration valid: {args.configuration}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
