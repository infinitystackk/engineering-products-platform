# Product Release Process

## Product Factory draft builder

The Product Factory workflow builds only the repository-owned fixed template. It runs the template tests, inspects the ZIP/manifest, records a digest and stores a tenant-scoped private draft. A tenant administrator can submit a draft to the private review queue. This is not an arbitrary or OS-isolated product build system.

## Marketplace release lifecycle

The source implements tenant-scoped owner drafts/uploads, archive and hash validation, versioned releases, submission to a private review queue, reviewer decisions, audit history, and a separate publisher-authorized publish endpoint. The public catalogue returns only published listings/releases. Development simulated purchase and entitlement-backed downloads are limited to the Development environment; production checkout and downloads fail closed.

Approval requires passing archive validation, passing test evidence, and a configured malware scan result of `passed` or `clean`. The publisher must be a separate configured allowlisted identity, the release must have reviewer approval, and its artifact digest must still match before publication. Checked-in reviewer and publisher allowlists are empty. No malware scanner is configured, so current candidates cannot pass review; no current package has a release approval or publication decision.

Runtime readiness is not established: the local running API returned 404 for owner/reviewer endpoints that exist in this checkout, the full current-source API database suite was unavailable, and no production hosting target, durable artifact store, production OIDC, backup/restore, or rollback procedure is configured. Do not treat source code, a no-database Product Factory verifier result, or a Development demo seed as a published release.

