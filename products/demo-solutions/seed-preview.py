"""Load curated solution ZIPs only into a fresh isolated package preview database."""
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import uuid

SQL = """
BEGIN;
LOCK TABLE product_registry.products IN ACCESS EXCLUSIVE MODE;
DO $$ BEGIN
  IF EXISTS (SELECT FROM product_registry.products) THEN
    RAISE EXCEPTION 'Expected an empty preview database';
  END IF;
END $$;
CREATE TEMP TABLE import_products AS
SELECT * FROM jsonb_to_recordset(:'rows'::jsonb) AS p(
  product uuid, release uuid, listing uuid, slug text, title text, summary text,
  category text, price integer, currency text, version text, digest text,
  path text, manifest jsonb);
INSERT INTO product_registry.products
  ("Id","Slug","Name","Description","CreatedAtUtc","UpdatedAtUtc")
SELECT product,slug,title,summary,now(),now() FROM import_products;
INSERT INTO product_registry.product_releases
  ("Id","ProductId","Version","ArtifactSha256","ArtifactRelativePath","ManifestJson",
   "Status","CreatedAtUtc","PublishedAtUtc")
SELECT release,product,version,digest,path,manifest,'published',now(),now() FROM import_products;
INSERT INTO catalogue.listings
  ("Id","ProductId","Category","Summary","PriceMinorUnits","Currency","IsPublished","SortOrder","CreatedAtUtc","UpdatedAtUtc")
SELECT listing,product,category,summary,price,currency,true,10,now(),now() FROM import_products;
COMMIT;
"""


def main():
    root, source = (Path(arg).resolve(strict=True) for arg in sys.argv[1:])
    if not root.name.startswith("epp-package-preview.") or not (root / ".package-preview").is_file():
        raise SystemExit("Expected a dedicated package preview directory")
    port = (root / "db/postmaster.pid").read_text().splitlines()[3]
    if not re.fullmatch(r"[0-9]{1,5}", port) or not (root / f".s.PGSQL.{port}").is_socket():
        raise SystemExit("Expected the isolated local PostgreSQL socket")
    index = json.loads((source / "inventory.json").read_text())
    if len(index) != 10 or len({item["slug"] for item in index}) != 10:
        raise SystemExit("Expected ten distinct reviewed packages")

    release = json.loads((source / "release-manifest.json").read_text())
    version = release["version"]
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version) or release["productCount"] != len(index):
        raise SystemExit("Invalid release manifest")
    if release["verification"]["freshExtraction"] != "passed" or release["productDigests"] != {
            item["file"]: item["sha256"] for item in index}:
        raise SystemExit("Release manifest and inventory disagree")

    rows = []
    verified = {}
    artifacts = root / "packages"
    for item in index:
        slug = item["slug"]
        if not re.fullmatch(r"[a-z0-9]+(-[a-z0-9]+)*", slug) or item["version"] != version:
            raise SystemExit("Unexpected package slug or release version")
        filename = f"{slug}-{version}.zip"
        if item["file"] != filename or item["snapshotAcceptance"] != "passed" or "SKIPPED" in item["operationalEvidence"]:
            raise SystemExit("Package acceptance evidence is incomplete")
        data = (source / filename).read_bytes()
        digest = hashlib.sha256(data).hexdigest()
        if item["sha256"] != digest:
            raise SystemExit("Unverified package")
        path = f"{slug}/{filename}"
        verified[path] = data
        row = dict(product=str(uuid.uuid4()), release=str(uuid.uuid4()), listing=str(uuid.uuid4()),
                   slug=slug, title=item["title"], summary=item["summary"], category=item["category"],
                   price=item["priceMinorUnits"], currency=item["currency"], version=item["version"],
                   digest=digest, path=path, manifest=item)
        rows.append(row)
    artifacts.mkdir(mode=0o700, exist_ok=False)
    for name, data in verified.items():
        path = artifacts / name
        path.parent.mkdir(mode=0o700)
        path.write_bytes(data)
    subprocess.run(["psql", "-X", "-q", "-v", "ON_ERROR_STOP=1", "-h", str(root), "-p", port,
                    "-U", "package_preview", "-d", "marketplace_package_preview",
                    "-v", f"rows={json.dumps(rows)}"], input=SQL, text=True, check=True)
    print(f"Loaded ten verified {version} packages into the isolated local catalogue.")


if __name__ == "__main__":
    main()
