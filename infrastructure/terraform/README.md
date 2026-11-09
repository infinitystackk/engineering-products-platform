# Terraform Infrastructure

This directory contains two complementary Terraform layers:

- `providers/{azure,aws,gcp}/network-baseline`: the platform's original, small network-baseline examples used by the existing Infrastructure Factory.
- `multi-cloud/`: a pinned Git submodule of [Ravi-kumar532/terraform-iac](https://github.com/Ravi-kumar532/terraform-iac), containing the broader multi-cloud infrastructure implementation.

The submodule is pinned to a specific source commit. Update it only through a reviewed platform PR after the source Terraform PR has passed its own validation gates. Clone the platform with submodules:

```bash
git clone --recurse-submodules https://github.com/Ravi-kumar532/engineering-products-platform.git
# or, after a normal clone:
git submodule update --init --recursive
```

## Multi-cloud implementation

- Azure: 19 Terraform modules.
- AWS: 16 Terraform modules.
- Google Cloud: 16 Terraform modules.
- All 51 module directories are composed into provider root configurations.
- Provider roots support typed repeatable resource arrays with stable keys.
- Example environments: dev, qa, staging and prod.
- CI/deployment templates use OIDC or workload identity federation and remote state backends.

Source layout: `multi-cloud/providers/{azure,aws,gcp}`. Operating guidance and security requirements are in `multi-cloud/docs/PRODUCTION_GRADE_INFRASTRUCTURE.md`.

## Verification and execution boundaries

The submodule integration is source availability, not proof of production readiness. The Terraform PR is still open/draft and its GitHub Actions jobs have failed before steps initialized. No successful Terraform fmt/validate/plan or sandbox deployment is recorded. The platform CI workflow validates the submodule when runner initialization is available.

No cloud apply/destroy is performed by the platform's existing Infrastructure Factory. No provider credentials are accepted by its configuration-generation API. Keep that boundary until execution, tenant-scoped credentials, approval policy, audit, plan artifact storage, policy checks, cancellation, state locking and recovery are implemented and tested.

No paid cloud resources may be provisioned without explicit approval. Never commit real tfvars, secrets, state files or plan files.
