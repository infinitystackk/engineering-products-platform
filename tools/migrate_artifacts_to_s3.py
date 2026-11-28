#!/usr/bin/env python3
"""Idempotently copy local marketplace artifacts into private S3 prefixes.

Dry-run is the default. Source files are never modified or deleted. Execution
requires explicit --execute and uses the caller's normal AWS credential chain.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import mimetypes
import sys
from pathlib import Path
from typing import Any


ROOT_PREFIXES = {
    "uploads": "candidate",
    "validated": "validated",
    "delivery-products": "published",
}
MAX_ARTIFACT_BYTES = 5 * 1024 * 1024 * 1024


class MigrationError(RuntimeError):
    pass


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as source:
        for chunk in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def enumerate_artifacts(artifact_root: Path) -> list[dict[str, Any]]:
    requested_root = artifact_root.expanduser().absolute()
    if requested_root.is_symlink():
        raise MigrationError(f"artifact root cannot be a symlink: {requested_root}")
    root = requested_root.resolve(strict=True)
    if not root.is_dir():
        raise MigrationError("artifact root must be an existing ordinary directory")

    records: list[dict[str, Any]] = []
    for directory, prefix in ROOT_PREFIXES.items():
        source_root = root / directory
        if not source_root.exists():
            continue
        if source_root.is_symlink() or not source_root.is_dir():
            raise MigrationError(f"artifact source root is not an ordinary directory: {directory}")
        for path in sorted(source_root.rglob("*")):
            if path.is_symlink():
                raise MigrationError(f"symlinks are not permitted in artifact roots: {path}")
            if not path.is_file():
                continue
            relative = path.relative_to(source_root)
            if any(part in (".", "..") for part in relative.parts):
                raise MigrationError(f"unsafe artifact path: {path}")
            size = path.stat().st_size
            if size > MAX_ARTIFACT_BYTES:
                raise MigrationError(f"artifact exceeds the supported 5 GiB single-object limit: {path}")
            key = "/".join((prefix, *relative.parts))
            record = {
                "source": str(path),
                "source_relative_path": f"{directory}/{relative.as_posix()}",
                "database_relative_path": database_path(directory, relative),
                "destination_key": key,
                "size_bytes": size,
                "sha256": sha256_file(path),
            }
            records.append(record)
    return records


def database_path(directory: str, relative: Path) -> str:
    if directory == "uploads":
        return f"owner-artifacts/{relative.as_posix()}"
    if directory == "validated":
        return f"validated-artifacts/{relative.as_posix()}"
    return f"delivery-products/{relative.as_posix()}"


def _existing_object_matches(s3: Any, bucket: str, key: str, expected_sha256: str) -> bool | None:
    try:
        head = s3.head_object(Bucket=bucket, Key=key)
    except Exception as error:
        response = getattr(error, "response", {})
        code = response.get("Error", {}).get("Code")
        status = response.get("ResponseMetadata", {}).get("HTTPStatusCode")
        if code in ("404", "NoSuchKey", "NotFound") or status == 404:
            return None
        raise

    response = s3.get_object(Bucket=bucket, Key=key)
    digest = hashlib.sha256()
    body = response["Body"]
    try:
        for chunk in iter(lambda: body.read(1024 * 1024), b""):
            digest.update(chunk)
    finally:
        body.close()
    return digest.hexdigest() == expected_sha256.lower()


def migrate_one(s3: Any, bucket: str, record: dict[str, Any]) -> str:
    match = _existing_object_matches(s3, bucket, record["destination_key"], record["sha256"])
    if match is True:
        return "verified-existing"
    if match is False:
        raise MigrationError(f"destination exists with different content: {record['destination_key']}")

    stage = record["destination_key"].split("/", 1)[0]
    extra_args = {
        "Metadata": {
            "sha256": record["sha256"],
            "migration-source": record["source_relative_path"][:512],
        },
        "ServerSideEncryption": "AES256",
        "ContentType": mimetypes.guess_type(record["source"])[0] or "application/octet-stream",
    }
    if stage == "candidate":
        extra_args["Tagging"] = "stage=candidate"
    try:
        with Path(record["source"]).open("rb") as body:
            s3.put_object(Bucket=bucket, Key=record["destination_key"], Body=body,
                          IfNoneMatch="*", **extra_args)
    except Exception as error:
        response = getattr(error, "response", {})
        status = response.get("ResponseMetadata", {}).get("HTTPStatusCode")
        code = response.get("Error", {}).get("Code")
        if status != 412 and code not in ("PreconditionFailed", "412"):
            raise
        match = _existing_object_matches(s3, bucket, record["destination_key"], record["sha256"])
        if match is not True:
            raise MigrationError(f"destination appeared with different content: {record['destination_key']}") from error
        return "verified-existing"

    head = s3.head_object(Bucket=bucket, Key=record["destination_key"])
    uploaded_hash = head.get("Metadata", {}).get("sha256", "").lower()
    if uploaded_hash != record["sha256"] or int(head.get("ContentLength", -1)) != record["size_bytes"]:
        raise MigrationError(f"post-upload metadata verification failed: {record['destination_key']}")
    if _existing_object_matches(s3, bucket, record["destination_key"], record["sha256"]) is not True:
        raise MigrationError(f"post-upload SHA-256 verification failed: {record['destination_key']}")
    return "uploaded-and-verified"


def run(artifact_root: Path, bucket: str, report_path: Path, execute: bool, s3: Any = None) -> dict[str, Any]:
    records = enumerate_artifacts(artifact_root)
    results = []
    for record in records:
        status = "planned"
        if execute:
            if s3 is None:
                raise MigrationError("S3 client is required for execution")
            status = migrate_one(s3, bucket, record)
        results.append({**record, "status": status})

    report = {
        "schemaVersion": "1.0",
        "bucket": bucket,
        "mode": "execute" if execute else "dry-run",
        "sourcePreserved": True,
        "artifacts": results,
    }
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    return report


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--artifact-root", type=Path, required=True)
    parser.add_argument("--bucket", required=True)
    parser.add_argument("--report", type=Path, required=True)
    parser.add_argument("--execute", action="store_true", help="perform S3 writes; otherwise only produce a dry-run report")
    args = parser.parse_args()
    client = None
    if args.execute:
        try:
            import boto3
        except ImportError:
            print("boto3 is required only for --execute; install tools/requirements-aws-migration.txt", file=sys.stderr)
            return 2
        client = boto3.client("s3")
    try:
        report = run(args.artifact_root, args.bucket, args.report, args.execute, client)
    except Exception as error:
        print(f"artifact migration failed: {error}", file=sys.stderr)
        return 1
    print(f"{report['mode']}: {len(report['artifacts'])} artifact(s); report: {args.report}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
