"""Exercise the live local marketplace with four separate demo identities."""
import hashlib
import http.cookiejar
import json
from pathlib import Path
import re
import secrets
import subprocess
import sys
import urllib.error
import urllib.request


def main():
    origin, location = sys.argv[1:]
    root = Path(location).resolve()
    if not (root / ".interactive-marketplace-demo").is_file():
        raise SystemExit("Expected an isolated demo directory")
    external = re.fullmatch(r"https://[a-z0-9-]+\.trycloudflare\.com", origin)
    if external:
        if origin != "https://" + (root / "interactive-host").read_text().strip():
            raise SystemExit("Expected the exact approved tunnel hostname")
        release = None
    elif re.fullmatch(r"http://127\.0\.0\.1:[0-9]+", origin):
        release = (root / "acceptance-release").read_text().strip()
    else:
        raise SystemExit("Expected localhost or the approved demo tunnel")
    users = json.loads((root / "verified-accounts.json").read_text())
    users.update(json.loads((root / "privileged-demo-accounts.json").read_text()))
    base = "/api/marketplace/reviews"
    sessions = {}
    jars = {}

    def call(role, route, code, data=None, content_type="application/json", extra=None):
        request = urllib.request.Request(origin + route,
                                         data=data if data is None or isinstance(data, bytes) else json.dumps(data).encode(),
                                         headers={"Content-Type": content_type, "Origin": origin, **(extra or {})})
        try:
            response = sessions[role].open(request, timeout=15)
        except urllib.error.HTTPError as failure:
            response = failure
        with response:
            if response.status != code:
                raise AssertionError(f"{role} {route}: expected HTTP {code}, got {response.status}")
            return response.read()

    for role in ("seller", "reviewer", "publisher", "buyer"):
        jars[role] = http.cookiejar.CookieJar()
        sessions[role] = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jars[role]))
        account = users[role]
        call(role, "/api/identity/login", 200, {key: account[key] for key in ("email", "password")})

    if external:
        assert all(any(cookie.secure for cookie in jar) for jar in jars.values())
        for route in ("/", "/catalogue", "/api/platform/status"):
            call("buyer", route, 200)
        for route in ("/api/workspaces", "/metrics", "/api/commerce/sandbox/stripe-events"):
            call("buyer", route, 404)
        call("buyer", "/api/identity/login", 403, {}, extra={"Origin": "https://unrelated.example"})
        owner = "/api/marketplace/owner/products"
        slug = "published-demo-" + secrets.token_hex(4)
        draft = {"slug": slug, "name": "Demo Release Review Field Guide",
                 "description": "A documentation-only package for release plan review and acceptance.",
                 "category": "devops", "summary": "Review, verify and promote the approved change.",
                 "priceMinorUnits": 1200, "currency": "USD"}
        product = json.loads(call("seller", owner, 201, draft))["productId"]
        call("buyer", f"{owner}/{product}", 404)
        csrf = json.loads(call("seller", owner + "/csrf-token", 200))["requestToken"]
        fixture = root / "packages/terraform-review-kit/1.0.0/terraform-review-kit-1.0.0.zip"
        package = fixture.read_bytes()
        manifest = {"schemaVersion": "1.0", "productSlug": slug, "version": "1.0.0",
                    "title": draft["name"], "description": draft["description"], "category": "devops",
                    "packageFormat": "zip", "artifactFileName": "demo-review-guide.zip",
                    "sha256": hashlib.sha256(package).hexdigest()}
        boundary = "epp" + secrets.token_hex(8)
        multipart = (f'--{boundary}\r\nContent-Disposition: form-data; name="manifestJson"\r\n\r\n'
                     f'{json.dumps(manifest)}\r\n--{boundary}\r\nContent-Disposition: form-data; '
                     'name="package"; filename="demo-review-guide.zip"\r\nContent-Type: application/zip\r\n\r\n').encode()
        multipart += package + f"\r\n--{boundary}--\r\n".encode()
        uploaded = json.loads(call("seller", f"{owner}/{product}/releases", 201, multipart,
                                   f"multipart/form-data; boundary={boundary}", {"X-CSRF-TOKEN": csrf}))
        release = uploaded["releaseId"]
        call("seller", f"{owner}/{product}/releases/{release}/submit", 200, {})
        subprocess.run([sys.executable, str(Path(__file__).with_name("record-release-evidence.py")),
                        str(root), release, "--allow-bundled-fixture"], check=True)

    queue = json.loads(call("reviewer", base, 200))
    item = next(candidate for candidate in queue if candidate["releaseId"] == release)
    slug = item["slug"]
    call("seller", base, 403)
    call("seller", f"{base}/{release}/approve", 403, {})
    call("publisher", f"{base}/{release}/approve", 403, {})
    call("publisher", f"{base}/{release}/publish", 409, {})
    evidence = item["metadata"]
    assert evidence["testEvidence"]["sha256"] == item["sha256"]
    assert evidence["security"]["malwareScanStatus"] in ("passed", "scanner-unavailable")
    call("reviewer", f"{base}/{release}/approve", 200, {"comment": "Reviewed the exact DEMO ZIP digest."})
    call("reviewer", f"{base}/{release}/publish", 403, {})
    approved = json.loads(call("publisher", base + "/approved-for-publication", 200))
    assert any(candidate["releaseId"] == release for candidate in approved)
    call("publisher", f"{base}/{release}/publish", 200, {})
    assert b'product-detail' in call("buyer", f"/products/{slug}", 200)
    call("buyer", f"/api/commerce/downloads/{slug}", 404)
    order = json.loads(call("buyer", f"/api/commerce/purchases/{slug}", 201, {}))
    assert order["isSimulation"] is True and order["paymentStatus"] == "simulation-only"
    history = json.loads(call("buyer", "/api/commerce/purchases", 200))
    assert any(row["purchaseId"] == order["purchaseId"] and row["hasActiveEntitlement"] for row in history)
    payload = call("buyer", f"/api/commerce/downloads/{slug}", 200)
    assert hashlib.sha256(payload).hexdigest() == item["sha256"]
    call("seller", f"/api/commerce/downloads/{slug}", 404)
    print(f"Review, separate publication, catalogue, simulated order and ZIP digest verified for {slug}")
    print("Seller reviewer/publisher privileges and cross-account download denied")


if __name__ == "__main__":
    main()
