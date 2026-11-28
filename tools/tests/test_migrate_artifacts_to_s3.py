import hashlib
import io
import json
import tempfile
import unittest
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).parents[1]))
from migrate_artifacts_to_s3 import MigrationError, enumerate_artifacts, migrate_one, run


class FakeS3:
    def __init__(self):
        self.objects = {}

    def head_object(self, Bucket, Key):
        if (Bucket, Key) not in self.objects:
            error = RuntimeError("missing")
            error.response = {"Error": {"Code": "404"}, "ResponseMetadata": {"HTTPStatusCode": 404}}
            raise error
        item = self.objects[(Bucket, Key)]
        return {"Metadata": item["metadata"], "ContentLength": len(item["body"])}

    def get_object(self, Bucket, Key):
        return {"Body": io.BytesIO(self.objects[(Bucket, Key)]["body"])}

    def put_object(self, Bucket, Key, Body, IfNoneMatch, **kwargs):
        if IfNoneMatch != "*":
            raise AssertionError("migration uploads must be conditional")
        if (Bucket, Key) in self.objects:
            error = RuntimeError("already exists")
            error.response = {"Error": {"Code": "PreconditionFailed"}, "ResponseMetadata": {"HTTPStatusCode": 412}}
            raise error
        self.objects[(Bucket, Key)] = {
            "body": Body.read(),
            "metadata": kwargs["Metadata"],
            "extra": kwargs,
        }


class ArtifactMigrationTests(unittest.TestCase):
    def test_dry_run_maps_storage_roots_and_preserves_sources(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "artifacts"
            files = {
                "uploads/tenant/product/candidate.zip": b"candidate",
                "validated/release.zip": b"validated",
                "delivery-products/sbom/product.spdx.json": b"sbom",
            }
            for name, body in files.items():
                path = root / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(body)
            report_path = Path(tmp) / "migration.json"

            report = run(root, "private-bucket", report_path, execute=False)

            self.assertEqual("dry-run", report["mode"])
            self.assertEqual(3, len(report["artifacts"]))
            keys = {entry["source_relative_path"]: entry["destination_key"] for entry in report["artifacts"]}
            self.assertEqual("candidate/tenant/product/candidate.zip", keys["uploads/tenant/product/candidate.zip"])
            self.assertEqual("validated/release.zip", keys["validated/release.zip"])
            self.assertEqual("published/sbom/product.spdx.json", keys["delivery-products/sbom/product.spdx.json"])
            for name, body in files.items():
                self.assertEqual(body, (root / name).read_bytes())
            self.assertEqual(report, json.loads(report_path.read_text()))

    def test_upload_is_verified_and_rerun_is_idempotent(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "artifacts"
            source = root / "delivery-products" / "package.zip"
            source.parent.mkdir(parents=True)
            source.write_bytes(b"same package")
            record = enumerate_artifacts(root)[0]
            s3 = FakeS3()

            self.assertEqual("uploaded-and-verified", migrate_one(s3, "private", record))
            self.assertEqual("verified-existing", migrate_one(s3, "private", record))
            self.assertEqual(b"same package", s3.objects[("private", "published/package.zip")]["body"])
            self.assertEqual(hashlib.sha256(b"same package").hexdigest(),
                             s3.objects[("private", "published/package.zip")]["metadata"]["sha256"])
            self.assertEqual(b"same package", source.read_bytes())

    def test_conflicting_destination_fails_without_overwrite(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "artifacts"
            source = root / "uploads" / "tenant" / "product" / "candidate.zip"
            source.parent.mkdir(parents=True)
            source.write_bytes(b"expected")
            record = enumerate_artifacts(root)[0]
            s3 = FakeS3()
            s3.objects[("private", record["destination_key"])] = {"body": b"other", "metadata": {}}

            with self.assertRaises(MigrationError):
                migrate_one(s3, "private", record)
            self.assertEqual(b"other", s3.objects[("private", record["destination_key"])]["body"])
            self.assertEqual(b"expected", source.read_bytes())


if __name__ == "__main__":
    unittest.main()
