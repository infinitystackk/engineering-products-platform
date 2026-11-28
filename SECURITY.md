# Security Policy

## Scope
This policy applies to the platform, Product Factory, product source packages, build workflows, and downloadable artifacts.

## Reporting
Do not publish exploitable vulnerabilities, credentials, private customer data, or sensitive logs in public issues. Report security concerns privately to the repository owner through GitHub's private vulnerability reporting capability when available.

## Development requirements
- Never commit credentials, tokens, private keys, or production configuration.
- Validate and authorize every customer-facing operation server-side.
- Verify payment-provider webhook signatures and enforce idempotency.
- Authorize downloads against server-side entitlements; use short-lived artifact URLs.
- Treat uploaded products and build scripts as untrusted code.
- Run builds in isolated environments with resource limits, timeouts, and least privilege.
- Scan dependencies and secrets; produce artifact checksums and SBOMs where appropriate.
- Keep audit events free of secrets and unnecessary personal data.

## Marketplace upload boundary

- Owner uploads are limited to 100 MiB ZIPs and validated against the product manifest, archive path/link/entry/expanded-size limits, and SHA-256 before persistence. The submitted code is never executed by the API.
- Uploaded bytes are stored beneath a tenant/product-specific local path. Artifact resolution rejects traversal and symlinked paths; the client sees only the manifest filename and digest. Demo Compose mounts the upload directory separately from read-only seed artifacts.
- Multipart upload requires the API antiforgery request token and authenticated same-site session. Owner APIs require a current tenant-admin identity and enforce the owner tenant on every product query.
- No malware scanner is configured. `not-configured` means not scanned; approval and publication remain blocked without actual scan and test evidence. Do not manually mark a package clean.
- Local upload storage is not production object storage and has no coordinated backup/retention policy.

## Response
Triage reports promptly, assess impact, contain exposure, patch and test the issue, and document remediation. Rotate any exposed credential immediately.
