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

## Response
Triage reports promptly, assess impact, contain exposure, patch and test the issue, and document remediation. Rotate any exposed credential immediately.
