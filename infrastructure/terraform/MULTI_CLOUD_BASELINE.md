# Multi-cloud infrastructure and identity baseline

## Design rule
Use capability interfaces in the platform and provider-native modules at the infrastructure edge. Do not attempt to hide material differences between Azure, AWS and GCP behind one lowest-common-denominator resource model.

## Provider mapping (illustrative, select per workload)
| Capability | Azure | AWS | Google Cloud |
|---|---|---|---|
| Workload identity | Managed Identity / Workload Identity Federation | IAM Roles Anywhere / OIDC federation | Workload Identity Federation |
| Secrets | Key Vault | Secrets Manager | Secret Manager |
| Object storage | Blob Storage | S3 | Cloud Storage |
| Managed Kubernetes | AKS | EKS | GKE |
| Managed PostgreSQL | Azure Database for PostgreSQL | RDS for PostgreSQL | Cloud SQL for PostgreSQL |
| Container registry | ACR | ECR | Artifact Registry |
| Monitoring | Azure Monitor | CloudWatch | Cloud Monitoring |

## Repository layout target
- infrastructure/terraform/modules/<capability> — provider-neutral composition contracts and policy checks.
- infrastructure/terraform/providers/azure|aws|gcp — native provider modules.
- infrastructure/terraform/environments/<environment>/<provider> — isolated root modules and state keys.
- infrastructure/bicep — Azure-native modules.
- infrastructure/cloudformation — AWS-native modules.
- scripts/powershell/modules/Platform.Automation — idempotent automation and validation.

## State and deployment controls
- Never commit state, plan files, provider credentials or tfvars containing secrets.
- Use remote encrypted state with locking and environment/provider-specific keys.
- OIDC federation and short-lived identities only; constrain issuer, subject, audience and repository/environment claims.
- Plan and policy checks run on pull requests. Apply requires protected environment approval and least-privilege role assignments.
- Separate subscriptions/accounts/projects for production and non-production; no shared broad administrator principal.
- Destructive changes require explicit approval and a reviewed plan.
- Module releases are immutable and semantically versioned.

## Current delivery status
This repository has a Terraform foundation placeholder and deployment documentation, not production-ready multi-cloud modules. The provider map and directory strategy are design guidance. No cloud resources are provisioned by this baseline.
