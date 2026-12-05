"""Build and acceptance-test deterministic demo products without local or cloud credentials."""
import argparse
import hashlib
import io
import json
from pathlib import Path
import subprocess
import sys
import tempfile
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parent
VERSION = "1.1.0"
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


def build(product):
    slug = product["slug"]
    example = product["example"].copy()
    files = {"check.py": (ROOT / "check.py").read_bytes()}
    if example.get("sha256") == "GENERATED":
        fixture = zipped({"README.md": b"# DEMO\nDocumentation-only seller archive fixture.\n"})
        files["examples/sample.zip"] = fixture
        example["sha256"] = hashlib.sha256(fixture).hexdigest()
    files["examples/pass.json"] = json_bytes(example)
    files["examples/fail.json"] = json_bytes(example | product["invalid"])
    manifest = {
        "slug": slug, "version": VERSION, "title": product["title"], "category": product["category"],
        "platform": product["platform"], "priceMinorUnits": product["price"], "currency": "USD",
        "summary": product["summary"], "input": product["input"], "executionMode": "read-only",
        "demo": True, "entrypoint": "python3 check.py examples/pass.json",
    }
    files["package.json"] = json_bytes(manifest)
    files["README.md"] = f"""# {product['title']}

DEMO · {VERSION} · {product['platform']}

{product['summary']}

## Install and run

Extract this ZIP into a new directory. Use Python 3.10 or newer. There are no third-party Python packages.

```sh
python3 check.py examples/pass.json
python3 check.py examples/fail.json
python3 test_package.py
```

The positive fixture returns JSON with `passed: true` and exit 0. The negative fixture returns
`passed: false`, a diagnostic, and exit 1. The tool does not provision, deploy, modify, or delete anything.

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
    files["CHANGELOG.md"] = b"# Changelog\n\n## 1.1.0\n\nReplace documentation-only demo with an executable read-only checker and test fixtures.\n"
    files["sbom.cdx.json"] = json_bytes({
        "bomFormat": "CycloneDX", "specVersion": "1.5", "version": 1,
        "metadata": {"component": {"type": "application", "name": slug, "version": VERSION}},
        "components": [],
    })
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
      - run: python3 test_package.py
"""
    files["azure-pipelines.yml"] = b"""trigger: none
pr: none
pool:
  vmImage: ubuntu-24.04
steps:
  - script: python3 test_package.py
    displayName: Validate extracted package
"""
    return manifest, zipped(files)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    products = json.loads((ROOT / "catalogue.json").read_text())
    if len(products) != 10 or len({product["slug"] for product in products}) != 10:
        raise SystemExit("Expected exactly ten distinct catalogue products")
    inventory = []
    with tempfile.TemporaryDirectory(prefix="epp-package-test-") as scratch:
        for product in products:
            manifest, archive = build(product)
            assert build(product)[1] == archive, "Package must be reproducible"
            extracted = Path(scratch) / manifest["slug"]
            extracted.mkdir()
            with ZipFile(io.BytesIO(archive)) as content:
                if content.testzip() is not None:
                    raise SystemExit("ZIP CRC check failed")
                content.extractall(extracted)
                included = sorted(content.namelist())
            subprocess.run([sys.executable, "test_package.py"], cwd=extracted, check=True, timeout=30,
                           capture_output=True)
            filename = f"{manifest['slug']}-{VERSION}.zip"
            (args.output / filename).write_bytes(archive)
            inventory.append(manifest | {"file": filename, "sha256": hashlib.sha256(archive).hexdigest(),
                                        "files": included, "acceptance": "passed"})
            print(f"{filename}: passed positive and rejection fixtures")
    (args.output / "inventory.json").write_bytes(json_bytes(inventory))
    (args.output / "SHA256SUMS").write_text(
        "".join(f"{item['sha256']}  {item['file']}\n" for item in inventory))
    (args.output / "engineering-products-1.1.0.zip").write_bytes(zipped({
        file: (args.output / file).read_bytes() for file in
        ["inventory.json", "SHA256SUMS", *(item["file"] for item in inventory)]
    }))


if __name__ == "__main__":
    main()
