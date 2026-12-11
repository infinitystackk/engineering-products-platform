# Production launch prerequisites

This runbook records the external setup needed to operate the existing Azure production workflows. It contains no credentials. Generate one-time runner tokens in GitHub and enter them only on the intended host.

## Local launch execution evidence — 2026-12-11

- The actual `ClamAvScanner.cs` compiled in a temporary .NET 10 harness and completed clean and in-memory EICAR scans against ClamAV 1.5.5/database 28208. Both returned matching pre-scan and post-scan SHA-256 evidence. The EICAR fixture was never written to disk or uploaded. This validates the scanner protocol locally, not the API upload/publish path or an AKS deployment.
- The one-shot ClamD protocol closes a command connection after its response. The API scanner now requests `VERSION` and `INSTREAM` on separate TCP connections; its test fake was updated to model that behavior. Full API tests remain unverified because NuGet package downloads time out in this environment.
- Playwright fixture tests completed: 19 passed, 1 skipped by the default offline-API condition; the offline-API case then passed separately with `PLAYWRIGHT_OFFLINE_API=1`. These do not establish API-backed buyer/seller acceptance.
- `terraform validate` succeeded for the Azure bootstrap, foundation, migration, release, and Azure network-baseline roots, and for the AWS network-baseline root, using backend-disabled initialization in a temporary copy. No state backend, plan, state write, or apply was used. GCP network-baseline validation was not confirmed. AWS marketplace validation found an unsupported S3 lifecycle `tag` block and a CloudWatch alarm reference to an undeclared `aws_lambda_function.frontend`; these need correction before that legacy root can validate. A later retry could not reach `registry.terraform.io` because shell DNS was unavailable.
- No GitHub Actions workflow, Azure resource, Terraform state, migration, DNS record, or live payment operation was started by this execution.

## Reuse the existing Mac runner

The existing `engineering-products-mac` installation is registered to the legacy repository and has no active runner service. Re-register that same installation for `https://github.com/infinitystackk/engineering-products-platform`, preserving its name and adding the `azure-terraform` label. GitHub supplies the default `self-hosted`, `macOS`, and `ARM64` labels.

1. In repository **Settings → Actions → Runners**, remove only the stale registration associated with the legacy repository. Generate fresh one-time remove/registration tokens through GitHub and enter them only on the existing Mac.
2. Stop and reconfigure the runner in `/Users/ravikumar/actions-runner`, keeping the runner name `engineering-products-mac` and adding `azure-terraform`. Do not paste tokens into chat, logs, tickets or repository files.
3. Start the runner service and confirm GitHub lists this same runner as **Online and idle** on the migrated repository before requesting a workflow run.

Do not create another runner, provision a VM, add an `azure-aks-private` label, or broaden the runner to another repository. Every enabled Azure infrastructure, application, AKS and public verification job targets this same Mac runner.

The job setup pins Terraform, installs `kubectl` matching the live cluster, and installs pinned `kubelogin` and Cosign versions. Existing CLI inspection found Azure CLI and Helm on the Mac, but no Terraform, kubectl, kubelogin, Docker or Docker Buildx in the current shell. Terraform and Kubernetes tools are installed per job; image build, local image tests, ACR push and rollback tagging require a running Docker engine with Linux/amd64 support on this same Mac. The publish job fails clearly until that toolchain is available. It does not install a daemon or create another VM. ACR metadata and signature checks use short-lived Entra tokens in a job-scoped temporary directory.

## Supply production DNS and identity settings

Use the owner-approved storefront `engineering-products.duckdns.org` and API `api-engineering-products.duckdns.org` names with DuckDNS (`duckdns.org`) for `AKS_WEB_HOST` and `AKS_API_HOST`. Verify the hostnames before use. The release needs a public ingress controller/class, a supported certificate integration, and a trusted certificate covering both names. DNS updates remain separately approved and must point only to the reviewed ingress address after it exists.

Keep the AKS control-plane endpoint and PostgreSQL private. DNS records must point only to the reviewed public ingress endpoint after it exists. DNS cutover remains a separate approval step.

## Payment and scanning provider setup

Keep payment acceptance in the provider's sandbox. Configure test-mode API credentials and a test webhook signing secret only in the protected production-test environment after code integration and endpoint validation; do not enable live mode. Live payment credentials, webhook activation, and charging customers require separate approval.

Provide a private ClamAV service or approved in-cluster deployment path reachable only by the scan worker. The scan path must report engine version, signature database freshness, result, artifact digest, and timestamp; publication must fail closed if the scanner is unavailable or its evidence is stale. Do not upload or publish malware fixtures; use harmless test packages and EICAR only in an isolated scanner test environment if later approved.
