"""Produce unsigned dependency findings for a pinned CycloneDX artifact."""
import argparse
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

from operate import digest, require, MAX


def scan(artifact, sbom, scanner, cache):
    artifact = artifact.resolve(strict=True)
    subject = digest(artifact)
    require(sbom.stat().st_size <= MAX, "SBOM exceeds size limit")
    payload = sbom.read_bytes()
    require(len(payload) <= MAX, "SBOM exceeds size limit")
    inventory = json.loads(payload)
    require(inventory["bomFormat"] == "CycloneDX" and inventory["specVersion"] in {"1.5", "1.6"},
            "Expected a supported CycloneDX inventory")
    component = inventory["metadata"]["component"]
    require({"alg": "SHA-256", "content": subject} in component["hashes"], "SBOM subject mismatch")
    dependencies = {row["purl"] for row in inventory["components"] if row.get("purl")}
    require(dependencies, "Dependency scanner requires identified PURL components")
    # Use a private working directory and ignore ambient scanner settings or suppressions.
    environment = {key: value for key, value in os.environ.items() if not key.startswith("TRIVY_")}
    with TemporaryDirectory(prefix="dependency-scan-") as scratch:
        work = Path(scratch)
        local_sbom = work / "input.cdx.json"
        report = work / "report.json"
        local_sbom.write_bytes(payload)
        subprocess.run([str(scanner), "--cache-dir", str(cache), "sbom", "--scanners", "vuln",
                        "--format", "json", "--list-all-pkgs", "--ignorefile", "/dev/null",
                        "--output", str(report), str(local_sbom)],
                       stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                       cwd=work, env=environment, timeout=300, check=True)
        require(report.stat().st_size <= MAX, "Scanner report exceeds size limit")
        results = json.loads(report.read_bytes())["Results"]
    require(isinstance(results, list), "Scanner returned no dependency coverage")
    covered = {package.get("Identifier", {}).get("PURL")
               for result in results for package in (result.get("Packages") or [])}
    require(dependencies <= covered, "Scanner did not cover all declared PURL components")
    findings = [finding for result in results for finding in (result.get("Vulnerabilities") or [])]
    require(digest(artifact) == subject, "Artifact changed during scan")
    return {"kind": "dependency-scan", "artifactSha256": subject,
            "sbomSha256": hashlib.sha256(payload).hexdigest(), "scanner": "trivy",
            "scannedAt": datetime.now(timezone.utc).isoformat(),
            "high": sum(finding["Severity"] == "HIGH" for finding in findings),
            "critical": sum(finding.get("Severity") not in {"HIGH", "MEDIUM", "LOW"} for finding in findings),
            }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("artifact", type=Path)
    parser.add_argument("sbom", type=Path)
    parser.add_argument("--scanner", required=True, type=Path)
    parser.add_argument("--cache-dir", required=True, type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(scan(args.artifact, args.sbom, args.scanner.resolve(strict=True),
                              args.cache_dir.resolve(strict=True)), sort_keys=True))
        return 0
    except (ValueError, KeyError, TypeError, OSError, subprocess.SubprocessError):
        print("Dependency scan withheld: input, scanner, database or coverage is unavailable", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
