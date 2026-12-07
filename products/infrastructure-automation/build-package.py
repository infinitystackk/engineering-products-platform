"""Create and verify the Azure Infrastructure Automation release archive."""

import argparse
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import subprocess
import tempfile
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parent
SLUG = "azure-infrastructure-automation"
VERSION = "1.0.0"
SECRETS = re.compile(rb"-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY-----|gh[pousr]_[A-Za-z0-9]{30,}|AKIA[A-Z0-9]{16}|sk_live_[A-Za-z0-9]{12,}")
MARKETPLACE = {
    "slug": SLUG, "version": VERSION, "provider": "Azure", "cloudProviders": ["Azure"],
    "title": "Azure Infrastructure Automation",
    "summary": "Deploy and operate isolated Azure infrastructure with reusable Terraform stacks and reviewed changes.",
    "category": "infrastructure",
    "releaseStatus": "candidate",
    "limitations": "Live Azure deployment and hosted CI require customer acceptance.",
}


def json_bytes(value):
    return (json.dumps(value, indent=2, sort_keys=True) + "\n").encode()


def checksum(data):
    return hashlib.sha256(data).hexdigest()


def collect():
    files = {}
    for path in ROOT.rglob("*"):
        relative = path.relative_to(ROOT)
        if any(part in {".git", ".terraform", "__pycache__"} for part in relative.parts):
            continue
        if path.is_symlink():
            raise ValueError(f"Symlink forbidden: {relative}")
        if path == Path(__file__) or not path.is_file():
            continue
        if path.name.startswith((".env", "terraform.tfstate")) or path.suffix in {".pem", ".key", ".pfx", ".p12", ".tfplan"}:
            raise ValueError(f"Sensitive path forbidden: {relative}")
        if path.name.endswith((".tfvars", ".tfvars.json", "backend.hcl")):
            raise ValueError(f"Only example customer values may ship: {relative}")
        if path.suffix in {".pyc", ".zip"}:
            continue
        data = path.read_bytes()
        if SECRETS.search(data):
            raise ValueError(f"Credential pattern in {relative}")
        files[relative.as_posix()] = data
    if not {"README.md", "tests/verify-package.py", "azure/stacks/foundation/main.tf"} <= files.keys():
        raise ValueError("Required package inputs missing")
    return files


def build(output):
    producer = ROOT.parent / "demo-solutions/build.py"
    spec = importlib.util.spec_from_file_location("epp_zip_format", producer)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    files = collect()
    files["manifest.json"] = json_bytes(MARKETPLACE | {"files": sorted(files), "acceptance": "local-only"})
    files["sbom.cdx.json"] = json_bytes({
        "bomFormat": "CycloneDX", "specVersion": "1.5", "version": 1,
        "metadata": {"component": {"type": "application", "name": SLUG, "version": VERSION}},
        "components": [{"type": "file", "name": n, "hashes": [{"alg": "SHA-256", "content": checksum(b)}]}
                       for n, b in sorted(files.items())],
    })
    files["SHA256SUMS"] = "".join(f"{checksum(value)}  {name}\n" for name, value in sorted(files.items())).encode()
    data = module.zipped(files)
    if data != module.zipped(files):
        raise ValueError("Package build is not deterministic")
    with tempfile.TemporaryDirectory(prefix="azure-package-acceptance-") as directory:
        archive = Path(directory) / "release.zip"
        archive.write_bytes(data)
        with ZipFile(archive) as zipped:
            if zipped.testzip() is not None:
                raise ValueError("Archive CRC check failed")
            zipped.extractall(directory)
        command = ["python3", "tests/verify-package.py"]
        subprocess.run(command, cwd=directory, check=True)
    output.mkdir(parents=True, exist_ok=True)
    name = f"{SLUG}-{VERSION}.zip"
    (output / name).write_bytes(data)
    (output / "marketplace-listing.json").write_bytes(json_bytes(MARKETPLACE | {
        "file": name, "sha256": checksum(data), "localAcceptance": True,
    }))
    (output / "SHA256SUMS").write_text(f"{checksum(data)}  {name}\n")
    print(name, checksum(data))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    build(parser.parse_args().output)
