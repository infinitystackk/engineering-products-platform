# Infrastructure and Cloud Engineering

The Infrastructure product combines the platform's Infrastructure Factory with the multi-cloud Terraform implementation linked under `infrastructure/terraform/multi-cloud`.

## Included implementation

- Azure, AWS and Google Cloud provider roots.
- 51 Terraform module directories (19 Azure, 16 AWS, 16 GCP) composed into their provider roots.
- Repeatable typed inputs with stable keys for multiple resource instances.
- Dev, QA, staging and production example configurations.
- Remote state backend bootstrap/configuration examples.
- OIDC / workload identity federation pipeline templates.
- Azure bulk Web App and SQL database input support, managed identity and Key Vault access patterns.
- Existing platform network-baseline configuration generation and input validation.

## Current integration status

The Terraform repository is included as a pinned Git submodule. The source PR remains open/draft and Terraform CLI validation has not yet succeeded because GitHub Actions jobs failed before initializing steps. The platform integration CI is added to validate all imported modules and provider roots; its result must be reviewed before this product is considered tested.

The existing platform API still generates a reviewable network-baseline package only. It does not execute Terraform, create cloud resources, manage live provider credentials, or perform plan/apply/destroy. These operations must not be represented as available in the UI until tenant isolation, short-lived identity, policy checks, approvals, audit trails, plan storage, cancellation, state recovery and end-to-end tests are implemented.

## Local checkout

```bash
git submodule update --init --recursive
```

Then follow `infrastructure/terraform/multi-cloud/README.md` and `docs/PRODUCTION_GRADE_INFRASTRUCTURE.md` inside the submodule. Never commit real environment tfvars, credentials, Terraform state or plan files.

## Acceptance

This is an integration milestone, not completion of the Infrastructure & Cloud Engineering product. Track backend, UI, persistent deployment records, identity/tenant security, approval workflows, Terraform validation/planning, inventory, drift, cost, lifecycle operations, automated tests, local demonstration, deployment and marketplace publishing in `docs/PRODUCT_CATALOGUE_COMPLETION_MATRIX.md`.
