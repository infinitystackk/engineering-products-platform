"""Record operator-reviewed evidence for the isolated local demo only."""
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import stat
import subprocess
import sys
import uuid
from zipfile import ZipFile

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from tools.solution_standards.checks.malware import scan_artifacts


def main():
    directory, release, *options = sys.argv[1:]
    release = str(uuid.UUID(release))
    root = Path(directory).resolve(strict=True)
    if root.name.startswith("epp-marketplace-demo.") and (root / ".interactive-marketplace-demo").is_file():
        user, database = "marketplace_demo", "marketplace_interactive_demo"
    elif root.name.startswith("epp-package-preview.") and (root / ".package-preview").is_file():
        user, database = "package_preview", "marketplace_package_preview"
        if options:
            raise SystemExit("Package preview requires real scan evidence")
    else:
        raise SystemExit("Expected a private local marketplace directory")
    if options not in ([], ["--allow-bundled-fixture"]):
        raise SystemExit("Unknown evidence option")
    port = (root / "db/postmaster.pid").read_text().splitlines()[3]
    if not re.fullmatch(r"[0-9]{1,5}", port) or not (root / f".s.PGSQL.{port}").is_socket():
        raise SystemExit("Expected the local demo PostgreSQL socket")

    def query(sql, **variables):
        command = ["psql", "-XAt", "-h", str(root), "-p", port, "-U", user,
                   "-d", database, "-v", "ON_ERROR_STOP=1"]
        for key, value in variables.items():
            command.extend(["-v", f"{key}={value}"])
        return subprocess.run(command, input=sql, text=True, capture_output=True, check=True).stdout.strip()

    record = query("""SELECT json_build_object('path', "ArtifactRelativePath", 'digest', "ArtifactSha256",
                    'manifest', "ManifestJson"::jsonb) FROM product_registry.product_releases
                    WHERE "Id" = :'release'::uuid AND "Status" = 'pending-review';
                    """, release=release)
    if not record:
        raise SystemExit("Only a pending-review release can receive evidence")
    record = json.loads(record)
    relative = PurePosixPath(record["path"])
    if len(relative.parts) != 4 or relative.parts[0] != "owner-artifacts" or ".." in relative.parts:
        raise SystemExit("Expected an isolated owner-upload path")
    uploads = root / "uploads"
    artifact = uploads.joinpath(*relative.parts[1:])
    if any(item.is_symlink() for item in (artifact, *artifact.parents) if item.is_relative_to(root)):
        raise SystemExit("Symbolic links are prohibited in demo artifacts")
    if not artifact.is_file() or artifact.stat().st_size > 2 * 1024 * 1024:
        raise SystemExit("This evidence runner accepts documentation ZIPs of at most 2 MiB")
    digest = hashlib.sha256(artifact.read_bytes()).hexdigest()
    if digest != record["digest"].lower():
        raise SystemExit("Uploaded package checksum differs from the recorded digest")
    manifest = record["manifest"]
    if manifest.get("security", {}).get("archiveValidation") != "passed":
        raise SystemExit("Existing API archive validation was not recorded")
    with ZipFile(artifact) as archive:
        entries = archive.infolist()
        if not entries or len(entries) > 25 or sum(entry.file_size for entry in entries) > 2 * 1024 * 1024:
            raise SystemExit("Demo ZIP exceeds documentation-only test limits")
        for entry in entries:
            filename = PurePosixPath(entry.filename)
            if (filename.is_absolute() or ".." in filename.parts or "\\" in entry.filename
                    or filename.suffix.lower() not in (".md", ".txt")
                    or stat.S_IFMT(entry.external_attr >> 16) not in (0, stat.S_IFREG)):
                raise SystemExit("Only regular documentation entries can be tested here")
            archive.read(entry).decode("utf-8")

    scan = scan_artifacts([artifact], timeout_seconds=45)
    checked = datetime.now(timezone.utc).isoformat()
    security = manifest["security"]
    security.pop("demoFixtureEvidence", None)
    security.pop("malwareScanEvidence", None)
    if scan["status"] == "PASSED":
        security["malwareScanStatus"] = "passed"
        security["malwareScanEvidence"] = scan["evidence"]
    else:
        security["malwareScanStatus"] = "unverified" if scan["status"] != "FAILED" else "failed"
        checks = scan["evidence"].get("results") or [scan]
        unavailable = all(item["verification"] in {"scanner-unavailable", "signature-date-unavailable", "stale-signatures"}
                          for item in checks)
        if options and unavailable:
            # This closed allowlist is maintained by the bundled catalogue seeder, not a seller.
            fixture = root / "packages/terraform-review-kit/1.0.0/terraform-review-kit-1.0.0.zip"
            if fixture.is_file() and not fixture.is_symlink() and hashlib.sha256(fixture.read_bytes()).hexdigest() == digest:
                security["malwareScanStatus"] = "scanner-unavailable"
                security["demoFixtureEvidence"] = {
                    "kind": "bundled-documentation-fixture", "sha256": digest, "checkedAtUtc": checked,
                }
    if hashlib.sha256(artifact.read_bytes()).hexdigest() != digest:
        raise SystemExit("Package changed during evidence collection")
    manifest["testEvidence"] = {
        "status": "passed", "sha256": digest, "checkedAtUtc": checked,
        "checks": ["bounded UTF-8 documentation entries", "ZIP CRC verification"],
    }
    result = query("""UPDATE product_registry.product_releases SET "ManifestJson" = :'evidence'::jsonb
                      WHERE "Id" = :'release'::uuid AND "Status" = 'pending-review'
                        AND lower("ArtifactSha256") = :'digest'
                      RETURNING "Id";
                   """, release=release, evidence=json.dumps(manifest), digest=digest)
    if not result.startswith(release):
        raise SystemExit("Release changed before evidence could be recorded")
    print(f"Evidence recorded for {release}; SHA-256 {digest}; malware status {security['malwareScanStatus']}")


if __name__ == "__main__":
    main()
