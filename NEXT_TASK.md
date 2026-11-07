# Next Task

Active milestone: authenticated vendor product publishing slice. The current uncommitted implementation is on `main`; see `IMPLEMENTATION_STATUS.md` for verified results and local modifications.

## Next implementation sequence

1. Configure a real OIDC authority/audience and provision vendor/publisher roles; add issuer/signature and role-mapping integration coverage.
2. Implement customer identity and order creation with a sandbox-only payment provider.
3. Add purchase entitlements and immutable order/version references.
4. Add authorized artifact downloads using short-lived URLs, audit events, expiry and revocation; first replace local filesystem storage with a private production object-store adapter and define quarantine retention/scanning gates.
5. Add deployment orchestration only after artifact authorization, approval, isolation, and audit controls are in place.

## Current publishing slice

- Vendor drafts and uploads require authenticated `sub` and `role=vendor` claims.
- Product releases are validated without extraction/execution, retained privately, and published only by `role=product-publisher`.
- API tests cover anonymous/forbidden access, ownership isolation, ZIP size/malformed/checksum failures, duplicate versions, and controlled publication.
- Production OIDC provider, malware/secret scanning, private object storage, purchases, entitlements, downloads, payments, and deployment orchestration are not complete.

## Safety

Inspect `git status --short` and preserve local modifications. No reset/clean/force push. Keep `main` and `develop`; preserve branches with open PRs. No live cloud apply, production deployment, external provider operation or live payment activation.
