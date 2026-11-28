#!/usr/bin/env python3
"""Generate a source-archive SPDX 2.3 SBOM without executing packaged code."""

import argparse
import hashlib
import json
import re
import sys
import zipfile
from datetime import datetime, timezone
from pathlib import Path


def generate_sbom(archive_path, output_path, slug, version):
    archive_path = Path(archive_path)
    output_path = Path(output_path)
    if not re.fullmatch(r"[a-z0-9]+(?:-[a-z0-9]+)*", slug):
        raise ValueError("slug must be lowercase kebab-case")
    if not re.fullmatch(r"\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?", version):
        raise ValueError("version must be semantic version syntax")
    if archive_path.is_symlink() or not archive_path.is_file() or archive_path.stat().st_size > 100 * 1024 * 1024:
        raise ValueError("archive must be a regular file under the 100 MiB limit")

    archive_sha256 = hashlib.sha256()
    with archive_path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            archive_sha256.update(block)
    package_ref = f"SPDXRef-Package-{slug}"
    file_records = []
    relationships = []
    expanded_bytes = 0
    with zipfile.ZipFile(archive_path, "r") as bundle:
        seen = set()
        for entry in bundle.infolist():
            member = Path(entry.filename)
            unix_type = (entry.external_attr >> 16) & 0xF000
            if member.is_absolute() or ".." in member.parts or unix_type not in (0, 0x8000, 0x4000):
                raise ValueError(f"unsafe archive entry: {entry.filename}")
            if entry.filename.endswith("/"):
                continue
            if entry.filename in seen or entry.file_size > 10 * 1024 * 1024:
                raise ValueError(f"duplicate or oversized archive entry: {entry.filename}")
            seen.add(entry.filename)
            expanded_bytes += entry.file_size
            if expanded_bytes > 100 * 1024 * 1024:
                raise ValueError("archive expanded size exceeds 100 MiB")
            content = bundle.read(entry)
            if len(content) != entry.file_size:
                raise ValueError(f"archive entry size mismatch: {entry.filename}")
            file_id = "SPDXRef-File-" + hashlib.sha256(entry.filename.encode("utf-8")).hexdigest()[:24]
            file_records.append({
                "fileName": "/" + entry.filename,
                "SPDXID": file_id,
                "checksums": [{"algorithm": "SHA256", "checksumValue": hashlib.sha256(content).hexdigest()}],
                "licenseConcluded": "NOASSERTION",
                "licenseInfoInFiles": ["NOASSERTION"],
                "copyrightText": "NOASSERTION",
                "fileTypes": ["SOURCE" if entry.filename.endswith((".py", ".ps1", ".sh", ".go", ".ts", ".cs")) else "TEXT"],
            })
            relationships.append({"spdxElementId": package_ref, "relationshipType": "CONTAINS", "relatedSpdxElement": file_id})
        metadata_entry = bundle.getinfo(f"{slug}/PRODUCT.json")
        metadata = json.loads(bundle.read(metadata_entry).decode("utf-8"))
        if metadata.get("slug") != slug or metadata.get("version") != version:
            raise ValueError("embedded product metadata does not match requested SBOM identity")

    package = {
        "name": slug,
        "SPDXID": package_ref,
        "versionInfo": version,
        "downloadLocation": "NOASSERTION",
        "filesAnalyzed": True,
        "licenseConcluded": "MIT",
        "licenseDeclared": "MIT",
        "copyrightText": "NOASSERTION",
        "checksums": [{"algorithm": "SHA256", "checksumValue": archive_sha256.hexdigest()}],
        "externalRefs": [{"referenceCategory": "PACKAGE-MANAGER", "referenceType": "purl", "referenceLocator": f"pkg:generic/{slug}@{version}"}],
    }
    document_namespace = f"https://engineering-products.invalid/spdx/{slug}/{version}/{archive_sha256.hexdigest()}"
    document = {
        "spdxVersion": "SPDX-2.3",
        "dataLicense": "CC0-1.0",
        "SPDXID": "SPDXRef-DOCUMENT",
        "name": f"{slug}-{version}",
        "documentNamespace": document_namespace,
        "creationInfo": {
            "creators": ["Tool: Engineering Solution Standards 1.0"],
            "created": datetime.now(timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z"),
        },
        "packages": [package],
        "files": file_records,
        "relationships": [{"spdxElementId": "SPDXRef-DOCUMENT", "relationshipType": "DESCRIBES", "relatedSpdxElement": package_ref}, *relationships],
        "annotations": [{
            "annotationDate": datetime.now(timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z"),
            "annotationType": "OTHER",
            "annotator": "Tool: Engineering Solution Standards 1.0",
            "comment": "Source archive file inventory. This SBOM does not enumerate the operating system or Python standard-library runtime.",
        }],
    }
    output_path.parent.mkdir(parents=True, exist_ok=True)
    encoded = json.dumps(document, indent=2, sort_keys=True) + "\n"
    if output_path.exists() or output_path.is_symlink():
        if output_path.is_symlink() or not output_path.is_file():
            raise ValueError(f"refusing to overwrite non-regular SBOM path: {output_path.name}")
        existing = json.loads(output_path.read_text(encoding="utf-8"))
        existing_checksum = existing.get("packages", [{}])[0].get("checksums", [{}])[0].get("checksumValue")
        existing_identity = (existing.get("packages", [{}])[0].get("name"), existing.get("packages", [{}])[0].get("versionInfo"))
        if existing.get("spdxVersion") != "SPDX-2.3" or existing_checksum != archive_sha256.hexdigest() or existing_identity != (slug, version):
            raise ValueError(f"refusing to overwrite immutable SBOM: {output_path.name}")
        document = existing
    else:
        output_path.write_text(encoded, encoding="utf-8")
    return document


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--slug", required=True)
    parser.add_argument("--version", required=True)
    args = parser.parse_args(argv)
    try:
        document = generate_sbom(args.archive, args.output, args.slug, args.version)
        print(json.dumps({"spdxVersion": document["spdxVersion"], "package": document["packages"][0]["name"],
                          "version": document["packages"][0]["versionInfo"], "fileCount": len(document["files"]),
                          "archiveSha256": document["packages"][0]["checksums"][0]["checksumValue"],
                          "sbom": str(args.output)}, sort_keys=True))
        return 0
    except (OSError, ValueError, KeyError, zipfile.BadZipFile, json.JSONDecodeError) as error:
        print(f"sbom-generation: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
