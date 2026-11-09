# Infrastructure Factory: current scope

The Infrastructure as Code workspace generates a reviewable Terraform package for one network baseline on Azure, AWS, or Google Cloud. It validates the request, returns readable source files and a deterministic ZIP, and includes an example remote-state backend configuration. It does not execute Terraform or contact cloud APIs.

## Capability status

| Capability | Status |
| --- | --- |
| Azure VNet and private subnet | Implemented package generation and input validation |
| AWS VPC and private subnet | Implemented package generation and input validation |
| Google Cloud VPC and private subnet | Implemented package generation and input validation |
| Other catalogue services | Planned; no deployable module |
| Terraform CLI format, init, validate, and plan | Not run by the API |
| Remote-state bucket/account bootstrap | Not implemented; must be provisioned and protected separately |
| Approval workflow, apply, destroy, inventory, drift, and cost estimate | Not implemented |

The API capability catalogue marks only `network-baseline` as implemented-validation-only. Plan validation accepts only the same module and network resource type. Product Factory provisioning, worker orchestration, Terraform execution, and provider credentials are outside this vertical slice.

## API

- `GET /api/iac/catalogue` returns providers, supported regions, backend type, and module maturity.
- `POST /api/iac/configurations/generate` accepts `schemaVersion`, `provider`, `environment`, `projectName`, `region`, `networkCidr`, `subnetCidr`, and `approvalRequired`.
- `POST /api/iac/plans/validate` validates the currently supported network-baseline plan contract.

Generation rejects unsupported fields, regions, environments, malformed project slugs, and CIDR ranges that are not valid contained IPv4 subnets. It never accepts credentials. Production requests require `approvalRequired: true`; this is a recorded intent only and does not constitute an approval workflow.

## Backend configuration and safe use

The generated `backend.hcl.example` uses Azure Storage with Entra ID/OIDC, S3 with encryption and Terraform's native lockfile, or GCS. The AWS native S3 lockfile requires Terraform 1.10 or newer. The GCS bucket should have object versioning enabled. These files contain placeholders because backend storage and its identity must exist before `terraform init`.

Review every generated file. Create the remote state store with encryption, versioning, locking, and least-privilege access. Use short-lived provider identity. In an isolated review environment, run `terraform fmt -check -recursive`, configure and initialize the backend as appropriate, then run `terraform validate` and generate a protected plan. Obtain the required human approval before any apply. The platform does not provide or automate these execution steps today.

No cloud resource is created by generating or downloading a package. The UI reports Terraform validation and plan as `Not run`, apply as disabled, and costs as unavailable.


## Multi-cloud Terraform source integration — 2026-11-09

The full multi-cloud Terraform implementation is linked at `infrastructure/terraform/multi-cloud` as a Git submodule, pinned to the reviewed source commit. It is not a replacement for this document's existing network-baseline generator. The platform API still only generates and validates the original network-baseline package; it does not execute the submodule's Terraform roots.

The linked implementation currently contains 19 Azure, 16 AWS and 16 Google Cloud module directories, provider root compositions, dev/qa/staging/prod examples, bootstrap roots, OIDC/WIF pipeline templates and operational documentation. Treat all these modules as **integrated source / validation pending** until Terraform CI successfully initializes and validates them and security, sandbox plan/apply, recovery and provider-specific tests are completed.

Use `git submodule update --init --recursive` after cloning. The parent repository workflow `.github/workflows/iac-multicloud-validation.yml` checks formatting and runs the imported repository's `scripts/terraform-validate.sh`.

The source repository's deployment workflow is retained as source documentation, but is not exposed as an execution endpoint by this platform. Production apply/destroy remains unavailable through the platform. Do not advertise a module as deployed, tested or production-ready solely because its Terraform files are present.
