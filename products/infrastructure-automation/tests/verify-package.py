"""Read-only structural and integrity acceptance for an extracted release."""
import hashlib
import json
from pathlib import Path
import subprocess

root = Path(__file__).resolve().parents[1]
manifest = json.loads((root / "manifest.json").read_text())
assert manifest["cloudProviders"] == ["Azure"]
assert manifest["releaseStatus"] == "candidate"
sums = {}
for line in (root / "SHA256SUMS").read_text().splitlines():
    expected, name = line.split("  ", 1)
    target = root / name
    assert target.resolve().is_relative_to(root) and target.is_file() and not target.is_symlink()
    assert hashlib.sha256(target.read_bytes()).hexdigest() == expected, name
    sums[name] = expected
sbom = json.loads((root / "sbom.cdx.json").read_text())
assert {entry["name"]: entry["hashes"][0]["content"] for entry in sbom["components"]} == {
    name: digest for name, digest in sums.items() if name != "sbom.cdx.json"}
assert set(manifest["files"]) == set(sums) - {"manifest.json", "sbom.cdx.json"}
for environment in ("dev", "test", "staging", "prod"):
    config = root / "azure/environments" / environment
    assert config.is_dir(), environment
    assert any(config.glob("*.example")), environment
for script in (root / "azure").rglob("*.sh"):
    subprocess.run(["bash", "-n", str(script)], check=True)
print(f"Verified {len(sums)} package hashes, file SBOM, Azure-only manifest, profiles and shell syntax.")
