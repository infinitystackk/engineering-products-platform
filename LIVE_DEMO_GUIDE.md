# Product Factory Live Demo Guide

This guide covers the local application only. It does not deploy or publish anything.

1. Apply the checked-in Product Factory migration to the local Development database using the repository EF workflow.
2. Start the API with `DOTNET_ENVIRONMENT=Development`, `ConnectionStrings__Postgres` configured, and a development signing key supplied through the existing identity configuration. Start the web app with `PLATFORM_API_URL` set to the API base URL.
3. Open `http://localhost:3000/account`, create/sign in to a local demo tenant administrator, then open `http://localhost:3000/console/product-factory`.
4. The dashboard loads tenant-persisted metrics, draft records and execution history. Run a GitHub issue query to demonstrate source-backed research if the public API is reachable. A rate-limit/network error is shown as an error; no sample result is substituted.
5. Open the evidence links and inspect confidence. Validate, then enter all eight scores and rationales. Save a human-authored solution specification.
6. Build a private issue-triage draft. The backend executes the fixed template tests, inspects the ZIP, persists the manifest/checksum and exposes a tenant-authorized package download. Inspect the visible test report and SHA-256.
7. Submit that draft to the private approval queue. The API rechecks tests, manifest, checksum and package and records the tenant-admin action. The status becomes `PendingApproval`; no public-publish control exists.

No AI provider is configured, no scheduler is running, and no approval decision or public publish action exists. The UI describes these gaps. Browser demonstration status must be recorded only after actually running and inspecting the browser session.

