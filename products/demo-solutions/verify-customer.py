"""Verify purchases and exact delivered bytes in an isolated local marketplace."""
import argparse
import hashlib
import http.cookiejar
import io
import json
from pathlib import Path
import re
import secrets
import sys
from urllib.error import HTTPError
from urllib.request import HTTPCookieProcessor, Request, build_opener
from zipfile import ZipFile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("origin")
    parser.add_argument("preview", type=Path)
    parser.add_argument("delivery", type=Path)
    args = parser.parse_args()
    preview = args.preview.resolve(strict=True)
    marker = preview / ".package-preview"
    if (not re.fullmatch(r"http://127\.0\.0\.1:[0-9]{1,5}", args.origin)
            or not preview.name.startswith("epp-package-preview.") or not marker.is_file()
            or args.origin != "http://127.0.0.1:" + (preview / "api-port").read_text().strip()):
        parser.error("Expected the exact API origin for the isolated package preview")
    inventory = json.loads((args.delivery / "inventory.json").read_text())
    if len(inventory) != 10 or len({item["slug"] for item in inventory}) != 10:
        parser.error("Expected ten distinct packages")

    def request(client, route, expected, body=None, headers=None):
        data = body if isinstance(body, bytes) or body is None else json.dumps(body).encode()
        call = Request(args.origin + route, data=data,
                       headers={"Content-Type": "application/json", **(headers or {})})
        try:
            response = client.open(call, timeout=20)
        except HTTPError as error:
            response = error
        with response:
            if response.status != expected:
                raise RuntimeError(f"{route}: expected HTTP {expected}, got {response.status}")
            return response.read()

    def register():
        session = build_opener(HTTPCookieProcessor(http.cookiejar.CookieJar()))
        email = f"acceptance-{secrets.token_hex(8)}@example.test"
        password = secrets.token_urlsafe(24) + "A7!"
        request(session, "/api/identity/register", 201, {
            "email": email, "password": password, "displayName": "Package Acceptance",
            "tenantName": "Isolated Package Acceptance",
        })
        login = build_opener(HTTPCookieProcessor(http.cookiejar.CookieJar()))
        request(login, "/api/identity/login", 200, {"email": email, "password": password})
        return login

    buyer, other = register(), register()
    results = []
    for item in inventory:
        slug = item["slug"]
        if not re.fullmatch(r"[a-z0-9]+(-[a-z0-9]+)*", slug):
            parser.error("Invalid package slug")
        details = json.loads(request(buyer, f"/api/catalogue/products/{slug}", 200))
        if details["version"] != item["version"] or details["artifactSha256"] != item["sha256"]:
            raise RuntimeError("Catalogue metadata differs from the release inventory")
        download = f"/api/commerce/downloads/{slug}"
        orders = f"/api/commerce/purchases/{slug}"
        request(buyer, download, 404)
        order = json.loads(request(buyer, orders, 201, {}))
        if order.get("isSimulation") is not True or order.get("paymentStatus") != "simulation-only":
            raise RuntimeError("Expected simulated checkout")
        request(buyer, orders, 409, {})
        request(other, download, 404)
        payload = request(buyer, download, 200)
        if hashlib.sha256(payload).hexdigest() != item["sha256"]:
            raise RuntimeError(f"{slug}: downloaded artifact digest differs")
        with ZipFile(io.BytesIO(payload)) as archive:
            manifest = json.loads(archive.read("package.json"))
            if archive.testzip() is not None or manifest["slug"] != slug or manifest["version"] != item["version"]:
                raise RuntimeError(f"{slug}: downloaded package manifest differs")
        results.append({"slug": slug, "version": item["version"], "sha256Verified": True,
                        "duplicateOrderDenied": True, "crossAccountDenied": True})
    history = json.loads(request(buyer, "/api/commerce/purchases", 200))
    if sum(item["hasActiveEntitlement"] is True for item in history) != len(results):
        raise RuntimeError("Order history does not contain all ten active entitlements")
    seller = register()
    slug = "launch-acceptance-" + secrets.token_hex(8)
    owner = "/api/marketplace/owner/products"
    draft = {"slug": slug, "name": "Acceptance package", "description": "Local upload acceptance.",
             "category": "devops", "summary": "Private review draft.", "priceMinorUnits": 500, "currency": "USD"}
    product = json.loads(request(seller, owner, 201, draft))["productId"]
    request(other, f"{owner}/{product}", 404)
    token = json.loads(request(seller, owner + "/csrf-token", 200))["requestToken"]

    def upload(member, expected):
        stream = io.BytesIO()
        with ZipFile(stream, "w") as archive:
            archive.writestr(member, "Isolated marketplace acceptance package.\n")
        payload = stream.getvalue()
        checksum = hashlib.sha256(payload).hexdigest()
        manifest = {"schemaVersion": "1.0", "productSlug": slug, "version": "1.0.0",
                    "title": draft["name"], "description": draft["description"], "category": "devops",
                    "packageFormat": "zip", "artifactFileName": "test.zip", "sha256": checksum}
        boundary = "epp" + secrets.token_hex(16)
        data = (f'--{boundary}\r\nContent-Disposition: form-data; name="manifestJson"\r\n\r\n'
                f'{json.dumps(manifest)}\r\n--{boundary}\r\nContent-Disposition: form-data; '
                f'name="package"; filename="test.zip"\r\nContent-Type: application/zip\r\n\r\n').encode()
        data += payload + f"\r\n--{boundary}--\r\n".encode()
        response = json.loads(request(seller, f"{owner}/{product}/releases", expected, data, {
            "Content-Type": f"multipart/form-data; boundary={boundary}", "X-CSRF-TOKEN": token,
        }))
        if expected == 201 and response["artifactSha256"] != checksum:
            raise RuntimeError("Uploaded release digest differs")
        return response

    verdict = upload("../outside.txt", 400)
    if "package" not in verdict.get("errors", {}):
        raise RuntimeError("Expected archive validation to reject traversal")
    release = upload("README.md", 201)["releaseId"]
    request(seller, f"{owner}/{product}/releases/{release}/submit", 200, {})
    request(seller, "/api/marketplace/reviews", 403)
    request(buyer, f"/api/catalogue/products/{slug}", 404)
    print(json.dumps({"mode": "isolated-local-api", "passed": True, "products": results,
                      "seller": {"submittedForReview": True, "draftPubliclyVisible": False,
                                 "crossTenantDenied": True, "reviewerAccessDenied": True,
                                 "archiveTraversalDenied": True}}, indent=2))


if __name__ == "__main__":
    sys.exit(main())
