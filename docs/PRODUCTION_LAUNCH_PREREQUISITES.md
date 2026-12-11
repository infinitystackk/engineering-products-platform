# Production launch prerequisites

This runbook records the external setup needed to operate the existing Azure production workflows. It contains no credentials. Generate one-time runner tokens in GitHub and enter them only on the intended host.

## Restore the Terraform runner

The existing `engineering-products-mac` runner is offline and its local registration targets the legacy repository. Register it at `https://github.com/infinitystackk/engineering-products-platform` with the additional label `azure-terraform`; GitHub supplies the default `self-hosted`, `macOS`, and `ARM64` labels.

1. In the organization repository, open **Settings → Actions → Runners** and remove the stale offline registration. Generate a fresh remove token only if the host's `config.sh remove` command requires it.
2. On the Mac runner host, stop its runner service if installed. From the existing runner installation directory, follow GitHub's **New self-hosted runner → macOS → ARM64** instructions. Use the generated one-time registration token locally; do not paste it into chat, a ticket, or repository files.
3. Add the `azure-terraform` label during configuration. Install/start the runner service using the commands generated for that host.
4. Confirm GitHub lists the runner as **Online** with `self-hosted`, `macOS`, `ARM64`, and `azure-terraform` before requesting any workflow run.

Do not reuse the old registration token or broaden the runner to unrelated repositories. The runner handles production Terraform plans and must remain restricted to the intended repository and workflows.

## Provide an isolated AKS runner

The AKS release workflow requires a dedicated Linux x64 self-hosted runner labeled `azure-aks-private` (GitHub also supplies `self-hosted`, `Linux`, and `X64`). Use Ubuntu 24.04 x64 or a compatible maintained Linux distribution. Place it on an approved private network that can resolve and reach the private AKS API, PostgreSQL private endpoint, Key Vault private endpoints, artifact Blob private endpoint, and ACR. Permit required outbound HTTPS to GitHub Actions, Microsoft Entra, Azure Resource Manager, image sources, and pinned deployment tooling.

Install and patch Azure CLI, `kubectl`, `kubelogin`, Helm, Docker/buildx, Cosign, `jq`, Python, Bash, `curl`, and OpenSSL. Register only this repository, restrict workflow access to the production deployment workflows, use a dedicated least-privilege identity, and enable per-job cleanup. Do not put Azure secrets on the runner; use the existing OIDC workflow identity. Verify private DNS and TLS from the runner before any deployment.

If there is no suitable private Linux host, provision one only after reviewing its exact Azure plan, monthly cost, network scope, identity, and cleanup plan. No VM or runner has been created by this task.

## Supply production DNS and identity settings

Provide two distinct hostnames, one for the storefront (`AKS_WEB_HOST`) and one for the API (`AKS_API_HOST`), plus the DNS provider and public zone that you control. The subscription currently has private DNS zones only. The release needs a public ingress controller/class, a DNS-01 certificate issuer, and a trusted certificate covering both names. The approved hostnames determine the OIDC callback URL after the configurable OIDC implementation is integrated; do not register a guessed callback URL.

Keep the AKS control-plane endpoint and PostgreSQL private. DNS records must point only to the reviewed public ingress endpoint after it exists. DNS cutover remains a separate approval step.

## Payment and scanning provider setup

Keep payment acceptance in the provider's sandbox. Configure test-mode API credentials and a test webhook signing secret only in the protected production-test environment after code integration and endpoint validation; do not enable live mode. Live payment credentials, webhook activation, and charging customers require separate approval.

Provide a private ClamAV service or approved in-cluster deployment path reachable only by the scan worker. The scan path must report engine version, signature database freshness, result, artifact digest, and timestamp; publication must fail closed if the scanner is unavailable or its evidence is stale. Do not upload or publish malware fixtures; use harmless test packages and EICAR only in an isolated scanner test environment if later approved.
