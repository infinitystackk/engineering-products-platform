"""Build and acceptance-test deterministic demo products without local or cloud credentials."""
import argparse
import hashlib
import io
import json
import re
from pathlib import Path
import subprocess
import sys
import tempfile
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parent
VERSION = "3.0.0"
STAMP = (2026, 12, 5, 0, 0, 0)


def json_bytes(data):
    return (json.dumps(data, sort_keys=True, indent=2) + "\n").encode()


def zipped(files):
    buffer = io.BytesIO()
    with ZipFile(buffer, "w", compression=ZIP_DEFLATED, compresslevel=9) as archive:
        for name, content in sorted(files.items()):
            meta = ZipInfo(name, STAMP)
            meta.create_system = 3
            meta.external_attr = 0o100644 << 16
            archive.writestr(meta, content, compress_type=ZIP_DEFLATED, compresslevel=9)
    return buffer.getvalue()


def build(product, version=VERSION):
    slug = product["slug"]
    example = product["example"].copy()
    files = {name: (ROOT / name).read_bytes() for name in ("check.py", "operate.py", "test_operation.py")}
    if slug in {"pipeline-release-checklist", "published-demo-0ce6b205", "seller-local-f542e0d57b"}:
        files["scan_dependencies.py"] = (ROOT / "scan_dependencies.py").read_bytes()
    assets = ROOT / "integrations" / slug
    for path in assets.rglob("*"):
        if path.is_file() and not path.is_symlink() and "__pycache__" not in path.parts and path.suffix != ".pyc":
            files["integrations/" + path.relative_to(assets).as_posix()] = path.read_bytes()
    files["OPERATIONS.md"] = (ROOT / "OPERATIONS.md").read_bytes()
    files["LICENSE.md"] = (ROOT.parent.parent / "LICENSE").read_bytes() if (ROOT.parent.parent / "LICENSE").is_file() else (
        b"# License\nCopyright remains with the project rights holder. No third-party code is bundled. "
        b"Use and redistribution are subject to the terms under which the package was supplied.\n")
    files["DEPENDENCIES.md"] = b"# Dependency inventory\nPython standard library. External executables are operator-installed; see OPERATIONS.md.\n"
    if example.get("sha256") == "GENERATED":
        fixture = zipped({"README.md": b"# DEMO\nDocumentation-only seller archive fixture.\n"})
        files["examples/sample.zip"] = fixture
        example["sha256"] = hashlib.sha256(fixture).hexdigest()
    files["examples/pass.json"] = json_bytes(example)
    files["examples/fail.json"] = json_bytes(example | product["invalid"])
    buyers = {
        "pipeline-release-checklist": "Release engineers",
        "terraform-review-kit": "Cloud infrastructure engineers",
        "argocd-sync-runbook": "GitOps and platform operators",
        "helm-values-workbook": "Application platform engineers",
        "slo-alert-playbook": "Site reliability engineers",
        "data-freshness-workbook": "Data platform engineers",
        "model-evaluation-scorecard": "ML platform engineers",
        "kubernetes-incident-notes": "Kubernetes on-call engineers",
        "published-demo-0ce6b205": "Release security reviewers",
        "seller-local-f542e0d57b": "Software package intake operators",
    }
    write_modes = {
        "pipeline-release-checklist": "approval-ledger and local digest store",
        "published-demo-0ce6b205": "optional approval ledger",
        "seller-local-f542e0d57b": "optional private staging",
        "data-freshness-workbook": "optional local destination publication",
        "terraform-review-kit": "saved plan outputs and separately approved apply",
        "helm-values-workbook": "separately invoked disposable-cluster lifecycle",
    }
    manifest = {
        "slug": slug, "version": version, "title": product["title"], "category": product["category"],
        "platform": product["platform"], "priceMinorUnits": product["price"], "currency": "USD",
        "summary": product["summary"], "input": product["input"], "executionMode": write_modes.get(slug, "read-only"),
        "targetBuyer": buyers[slug], "runtime": "Python 3.10+; product tools listed in OPERATIONS.md",
        "supportScope": "Documented interfaces and acceptance boundaries in OPERATIONS.md",
        "demo": True, "entrypoint": "python3 check.py examples/pass.json",
        "operationalEntrypoint": "python3 operate.py operation.json",
    }
    files["package.json"] = json_bytes(manifest)
    files["README.md"] = f"""# {product['title']}

{version} · {product['platform']}

{product['summary']}

Intended for **{buyers[slug]}**. Operating scope: {manifest["executionMode"]}.

## Install and run

Extract this ZIP into a new directory. Use Python 3.10 or newer. There are no third-party Python packages.

```sh
python3 check.py examples/pass.json
python3 check.py examples/fail.json
python3 test_package.py
python3 test_operation.py
```

The positive fixture returns JSON with `passed: true` and exit 0. The negative fixture returns
`passed: false`, a diagnostic, and exit 1. The tool does not provision, deploy, modify, or delete anything.

## Run the operational workflow

See `OPERATIONS.md` for the configuration fields for this product, required permissions, and failure handling.
Use `python3 operate.py operation.json` only with reviewed operator configuration. The release kit
executes explicitly configured local tools. Snapshot validation remains available through `check.py`.

## Use your own input

{product['input']} Copy the shape from `examples/pass.json` and pass your own redacted JSON path.
Keep credentials out of snapshots, CI and ZIPs. Run the verifier from the extracted directory.

## Operate and recover

Treat findings as a hold on promotion. Correct the source configuration through your existing review
process and rerun against a new snapshot. Preserve the previous approved revision and digest for
rollback through your own deployment tooling. This package provides checks and evidence, not live automation
for deployment, remediation or rollback. A passing result applies only to the supplied snapshot.

## Package contents

- `check.py` read-only checker
- `examples/` passing and failing inputs
- `test_package.py` package acceptance test
- `package.json`, `sbom.cdx.json`, and `CHANGELOG.md` release evidence
- CI examples for GitHub Actions and Azure DevOps

The Python standard library is the only runtime dependency. The SBOM inventories the package;
it does not claim to audit the host Python installation.
""".encode()
    files["ACCEPTANCE.md"] = b"""# Acceptance

- Extract into a private directory and verify SHA256SUMS.
- Run the snapshot and operational tests documented in README.md.
- Compare the result with the operator guide and the external release inventory.
- A CLI protocol fixture establishes only the request/response boundary.
- Verify hosted pipelines, external provider access and live rollback in a separately approved sandbox.
"""
    files["CHANGELOG.md"] = b"# Changelog\n\n## 1.2.0\n\nAdd an operational workflow, extracted acceptance tests and integration guidance.\n\n## 1.1.0\n\nReplace documentation-only demo with an executable read-only checker and test fixtures.\n"
    files["test_package.py"] = b"""import json
from pathlib import Path
import subprocess
import sys
import unittest


class Acceptance(unittest.TestCase):
    def test_examples(self):
        root = Path(__file__).resolve().parent
        for example, expected in (("pass", 0), ("fail", 1)):
            with self.subTest(example=example):
                result = subprocess.run(
                    [sys.executable, "check.py", f"examples/{example}.json"],
                    cwd=root, capture_output=True, text=True, timeout=15)
                self.assertEqual(result.returncode, expected, result.stderr)
                payload = json.loads(result.stdout)
                self.assertEqual(payload["passed"], expected == 0)
                self.assertEqual(bool(payload["findings"]), expected != 0)


if __name__ == "__main__":
    unittest.main()
"""
    files[".github/workflows/validate.yml"] = b"""name: Validate package
on: workflow_dispatch
permissions:
  contents: read
jobs:
  validate:
    runs-on: ubuntu-24.04
    steps:
      - uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683
        with:
          persist-credentials: false
      - run: python3 test_package.py && python3 test_operation.py
"""
    files["azure-pipelines.yml"] = b"""trigger: none
pr: none
pool:
  vmImage: ubuntu-24.04
steps:
  - script: python3 test_package.py && python3 test_operation.py
    displayName: Validate extracted package
"""
    if version not in {"1.1.0", "1.2.0"}:
        files["CHANGELOG.md"] += f"\n## {version}\n\nSee OPERATIONS.md for the operational changes and acceptance boundaries.\n".encode()
    files["sbom.cdx.json"] = json_bytes({
        "bomFormat": "CycloneDX", "specVersion": "1.5", "version": 1,
        "metadata": {"component": {"type": "application", "name": slug, "version": version}},
        "components": [
            {"type": "file", "name": name,
             "hashes": [{"alg": "SHA-256", "content": hashlib.sha256(value).hexdigest()}]}
            for name, value in sorted(files.items())
        ],
    })
    files["SHA256SUMS"] = "".join(f"{hashlib.sha256(value).hexdigest()}  {name}\n"
                                    for name, value in sorted(files.items())).encode()
    return manifest, zipped(files)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--product", action="append", help="Build only this catalogue slug; repeat to select more")
    parser.add_argument("--version", default=VERSION, help="Version for the selected local package candidates")
    args = parser.parse_args()
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", args.version):
        parser.error("--version must have three numeric components")
    args.output.mkdir(parents=True, exist_ok=True)
    products = json.loads((ROOT / "catalogue.json").read_text())
    if len(products) != 10 or len({product["slug"] for product in products}) != 10:
        raise SystemExit("Expected exactly ten distinct catalogue products")
    if args.product:
        known = {product["slug"] for product in products}
        if set(args.product) - known:
            parser.error("--product contains an unknown catalogue slug")
        products = [product for product in products if product["slug"] in args.product]
    inventory = []
    with tempfile.TemporaryDirectory(prefix="epp-package-test-") as scratch:
        for product in products:
            manifest, archive = build(product, args.version)
            assert build(product, args.version)[1] == archive, "Package must be reproducible"
            extracted = Path(scratch) / manifest["slug"]
            extracted.mkdir()
            with ZipFile(io.BytesIO(archive)) as content:
                if content.testzip() is not None:
                    raise SystemExit("ZIP CRC check failed")
                content.extractall(extracted)
                included = sorted(content.namelist())
            subprocess.run([sys.executable, "test_package.py"], cwd=extracted, check=True, timeout=30,
                           capture_output=True)
            result = subprocess.run([sys.executable, "test_operation.py"], cwd=extracted,
                                    timeout=180, capture_output=True, text=True, check=False)
            if result.returncode:
                raise SystemExit(f"{manifest['slug']} operational acceptance failed:\n{result.stderr}")
            operation = result.stdout.strip()
            filename = f"{manifest['slug']}-{args.version}.zip"
            (args.output / filename).write_bytes(archive)
            inventory.append(manifest | {"file": filename, "sha256": hashlib.sha256(archive).hexdigest(),
                                        "files": included, "snapshotAcceptance": "passed",
                                        "operationalEvidence": operation})
            print(f"{filename}: {operation}")
    (args.output / "inventory.json").write_bytes(json_bytes(inventory))
    (args.output / "SHA256SUMS").write_text(
        "".join(f"{item['sha256']}  {item['file']}\n" for item in inventory))
    manifest = {"version": args.version, "productCount": len(inventory),
                "productDigests": {item["file"]: item["sha256"] for item in inventory},
                "verification": {"freshExtraction": "passed", "kubernetesLive": "not-executed",
                                 "azureLive": "not-executed", "hostedCI": "not-executed"}}
    (args.output / "release-manifest.json").write_bytes(json_bytes(manifest))
    (args.output / f"engineering-products-{args.version}.zip").write_bytes(zipped({
        file: (args.output / file).read_bytes() for file in
        ["inventory.json", "SHA256SUMS", "release-manifest.json", *(item["file"] for item in inventory)]
    }))


if __name__ == "__main__":
    main()
