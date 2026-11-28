# Product Security Standards

Research data and product inputs are untrusted. The current builder accepts no customer source or upload. It executes only a fixed Python unit-test command against the checked-in issue-triage template, with no shell, cleared environment, temporary tenant-scoped workspace, bounded timeout and no production credentials. The package is inspected through the platform's existing path/link/resource checks and SHA-256 manifest verification. Artifact access requires tenant-admin authentication and tenant ownership.

This is not OS-level isolation. No vulnerability scanner, secret scan, dependency scan, SBOM, provenance, malware quarantine, independent security review, or publication gate is implemented. Do not build/publish arbitrary products through this runner. The issue-triage utility itself reads bounded local CSV, refuses symbolic-link input and overwrite, uses only the Python standard library, and makes no network requests.

