# AKS public application ingress

## Selected path

The AKS Kubernetes API stays private (`private_cluster_enabled = true`). Only the application ingress receives a public address. The storefront and API keep their existing `ClusterIP` Services; the ClamAV service remains cluster-internal. The existing ingress routes `/` on `engineering-products.duckdns.org` to the Next.js service and `/` on `api-engineering-products.duckdns.org` to the .NET API without path rewriting.

The single ingress path is:

```text
Internet :80/:443
    -> Standard Azure Load Balancer (AKS-managed)
    -> Terraform-managed static Standard IPv4 in the AKS node resource group
    -> F5 NGINX Ingress Controller Service (LoadBalancer, externalTrafficPolicy=Local)
    -> marketplace Ingress (epp-public class)
    -> Next.js / .NET ClusterIP Services
```

Terraform creates the stable IP in the existing deployment resource group after the cluster and protects it from accidental deletion. The Terraform OIDC identity therefore does not need added rights to the AKS-managed node resource group. AKS attaches the IP to its Standard Load Balancer using the documented `azure-pip-name` Service annotation and receives Network Contributor only on this public IP resource. The Kubernetes API endpoint, PostgreSQL, Key Vault, Blob Storage, ClamAV and application Services remain private. The ingress controller has no Azure credentials; application pods keep their existing separate workload identities.

F5 NGINX Ingress Controller is distinct from the retired Kubernetes community `ingress-nginx` project. The selected upstream Helm chart is pinned to chart `2.9.1` / controller `5.8.1`, and its controller image uses a SHA-256 digest. It watches only the `marketplace` namespace, uses a non-default `epp-public` IngressClass, disables snippets and custom-resource APIs, runs two replicas and has a one-pod disruption budget.

## Trade-offs

| Option | Fit for this cluster | Trade-off |
| --- | --- | --- |
| Azure Standard Load Balancer alone | Not enough | Layer 4 only; it cannot route two hostnames, terminate app TLS or apply HTTP limits/headers. |
| Standard Load Balancer + F5 NGINX | Selected | Reuses AKS's Standard Load Balancer and VNet; one static IPv4 and one controller. OSS controller operations/upgrades remain ours. Supports the existing CNI Overlay/Cilium network and the 110 MiB API request cap. |
| Azure Application Gateway v2 with AGIC | Not selected | Managed Layer 7 service with TLS and WAF options, but adds a separate billable gateway, subnet/IP planning, controller integration and more networking configuration. No such gateway exists in the declared Terraform. |
| Application Gateway for Containers | Not selected | Managed L7 option compatible with CNI Overlay/Cilium, but needs a dedicated delegated `/24` and additional Azure resources. The managed AKS Gateway API integration remains preview in the reviewed guidance, so this launch does not take that dependency. |
| AKS application-routing Gateway API / Istio | Not selected | Managed gateway direction, but the reviewed implementation is preview and its documented configuration does not provide the request-body limit needed for this package upload API. |

References: [AKS static public IP](https://learn.microsoft.com/en-us/azure/aks/static-ip), [F5 NGINX Ingress Controller configuration](https://docs.f5.com/nginx-ingress-controller/configuration/ingress-resources/advanced-configuration-with-annotations/), [F5 chart values](https://github.com/nginx/kubernetes-ingress/blob/v5.8.1/charts/nginx-ingress/values.yaml), [AKS Standard Load Balancer probes](https://learn.microsoft.com/en-us/azure/aks/configure-load-balancer-standard), [Application Gateway for Containers networking](https://learn.microsoft.com/en-us/azure/application-gateway/for-containers/container-networking), [AKS Gateway API](https://learn.microsoft.com/en-us/azure/aks/app-routing-gateway-api), [community ingress-nginx retirement](https://kubernetes.github.io/ingress-nginx/).

## TLS, routing, and limits

`cert-manager` is installed once from the official OCI Helm chart, pinned to `v1.21.3`. The production `ClusterIssuer` uses Let's Encrypt HTTP-01 and the `epp-public` IngressClass. It stores its ACME account key in a Kubernetes Secret; no DuckDNS API token or other static cloud credential is used. Ingress-shim issues a single certificate for both hosts into `marketplace-ingress`. The edit-in-place HTTP-01 annotation lets the controller serve challenges while normal HTTP traffic is redirected. cert-manager renews the certificate automatically; the release checks its names and expiry.

Production ingress annotations enforce 308 HTTP-to-HTTPS redirects, HSTS, `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Cross-Origin-Opener-Policy` (`same-origin-allow-popups` keeps OIDC popups available), and `X-Permitted-Cross-Domain-Policies`. TLS accepts TLS 1.2 and 1.3. The API's 110 MiB request cap matches the existing ASP.NET upload bound; 10-second connect and 180-second read/send timeouts cover malware scanning and large package transfers. The inbound TCP idle timeout is five minutes (above the 180-second application proxy timeout). No snippet annotations are enabled. Azure health probes use `/healthz`, run every five seconds and require two consecutive failures before removing a node from the Standard Load Balancer pool. With `externalTrafficPolicy: Local`, probe health comes from the node's Kubernetes health-check port.

The DuckDNS A records must be pointed to the Terraform output IP before Let's Encrypt can issue the production certificate. DNS changes are intentionally manual and separately approved. No external-DNS controller or DuckDNS credential is introduced.

## Controlled activation sequence

1. Review the existing guarded `plan-aks-foundation` output. It may include the AKS foundation resources as well as `azurerm_public_ip.aks_ingress`; do not apply until the complete plan, subscription/region capacity, and spend are approved. The current guard permits this IP create only in the AKS foundation scope and only as a create. The AKS private-cluster setting is retained.
2. After the reviewed foundation apply, read `aks_ingress_public_ip` from Terraform output and confirm the private-cluster property and node resource group from Azure.
3. Dispatch `Azure AKS production release` with `operation=install-aks-ingress` only after explicit production-operation approval. It checks that the API is private, that the Standard static IP exists, and that no other public `LoadBalancer` Service is present; then it installs the pinned ingress and cert-manager charts, creates the production HTTP-01 issuer, waits for ready controller replicas, and checks that only ports 80/443 expose the expected IP.
4. Update both approved DuckDNS A records to that IP under separate DNS-cutover approval.
5. Run the already controlled database migration and `deploy-aks` operations under their existing approvals. The production Helm values attach the two hosts, certificate issuer, size/timeouts and secure headers; application Services remain `ClusterIP`.
6. Run `configure-aks-tls`, `verify-aks-dns-tls`, and external HTTPS smoke checks after propagation. These verify certificate SANs/expiry, DNS-to-ingress address, HTTP redirects, health routes, response security headers, API hostname access, and anonymous authentication/download denial.

The workflow is protected for `main`, OIDC-authenticated and connects to the private API from the approved private runner group. This implementation does not make the API endpoint public and does not dispatch any workflow by itself.

## Health checks and rollback

The install operation waits for both controller pods, the chart-managed IngressClass, and the LoadBalancer Service's expected IP, ports and local health-probe policy. The application release uses Helm `--atomic`; a failed rollout reverts to its previous release revision. For a controller regression, inspect `helm history nginx-ingress -n ingress-nginx`, then roll back to a reviewed known-good revision with `helm rollback nginx-ingress <revision> -n ingress-nginx --wait --timeout 10m`. Keep the static IP and TLS Secret during rollback; do not delete the public IP while DNS points at it. To revert routing, roll back the `marketplace` Helm release to its known-good revision and re-run the HTTPS and authorization smoke checks. If DNS was cut over, restore the previously recorded A-record values as a separately approved DNS action.

## Cost and operational effect

This avoids a second managed gateway. The Standard static public IPv4 is a billable Azure resource; the AKS Standard Load Balancer has rule and processed-data charges. Two ingress replicas and cert-manager components consume the existing AKS node capacity; they do not create another VM or runner. Let's Encrypt certificate issuance has no certificate fee. Exact monthly cost depends on Central India retail rates, selected subscription terms, traffic, and current AKS capacity; check the actual Terraform plan and Azure Pricing Calculator before approving Apply. The public endpoint increases exposure only for ports 80/443 on the application ingress.

## Verification status

Local Helm rendering confirms both hosts map to the intended Services, the application Services remain `ClusterIP`, and the production TLS/redirect/header/size/timeouts render. Focused Python contract tests, ingress certificate checker tests, `bash -n`, Helm lint and `git diff --check` are run from the source worktree. The environment cannot resolve the public Helm chart host, has no Terraform CLI, and has no production AKS API or DNS access for this work. Therefore the F5 chart package has not been rendered locally, Terraform has not been validated/planned, and no cloud, DNS, TLS issuance, routing, or external health check is claimed as completed. No cloud resource, state, Kubernetes object, workflow, DNS record, or production app was changed.
