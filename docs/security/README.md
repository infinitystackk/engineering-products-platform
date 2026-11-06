# Security Guides

Security work is tracked across the platform and Product Factory.

Current baseline:
- Keep secrets out of source control.
- Bind local PostgreSQL to loopback.
- Use least-privilege GitHub Actions permissions.
- Treat product build inputs as untrusted.
- Never provide production credentials to build jobs.
- Enforce server-side authorization for future purchases and downloads.

Before a public or production release, add a threat model, dependency and secret scanning, artifact integrity verification, and focused authorization/security tests.
