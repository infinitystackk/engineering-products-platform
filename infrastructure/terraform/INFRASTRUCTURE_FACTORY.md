# Infrastructure Factory

The Infrastructure Factory provides two distinct outputs:

1. A generated network-baseline package for Azure, AWS or Google Cloud.
2. A source-backed ZIP export of selected modules from the pinned multi-cloud Terraform submodule.

Generating or exporting files never runs Terraform, accesses cloud credentials, creates remote state, or deploys cloud resources.

## Module catalogue and export

The catalogue contains 51 source modules: 19 Azure, 16 AWS and 16 Google Cloud. Users select individual modules in the provider catalogue or use **Select all** to export every module for the selected provider.

The module export API reads the actual files from the pinned submodule mounted at `IaC:SourceRoot` (Docker default: `/opt/terraform-iac`). The API validates the provider, environment, project slug, region, module IDs and source paths; it rejects unrecognized request properties such as credentials. It copies the selected module directories without replacing their Terraform implementation with generated placeholders.

The free demo ZIP uses the selected-module layout below. It is authenticated and limited to three modules for one provider; it deliberately excludes the complete provider source root.

```text
terraform-iac/
  README.md
  bootstrap/
    main.tf
    backend.tf
    backend.hcl.example
    providers.tf
    versions.tf
    variables.tf
    outputs.tf
    environments/
      <environment>/
        parameters.tf
        parameters.tfvars
  module/
    <provider>/
      <module-id>/
        main.tf
        variables.tf
        outputs.tf
        versions.tf
        ...
```

The bootstrap root composes selected modules using local module sources. Module input declarations are generated as nullable root variables and listed in the environment `parameters.tfvars` as `null` placeholders; users must provide valid values for their selected modules before planning. Review module outputs and complete the bootstrap outputs file as needed. The environment `parameters.tf` records the selected environment/project locals; the `.tfvars` file is passed explicitly to Terraform.

From the extracted archive:

```bash
cd terraform-iac/bootstrap
# Review parameters.tfvars and backend.hcl.example first.
terraform init -backend-config=backend.hcl.example
terraform fmt -check -recursive
terraform validate
terraform plan -var-file=environments/<environment>/parameters.tfvars
```

The backend HCL file is a template. Provision the remote state store separately with encryption, versioning, locking and least-privilege access. Configure short-lived OIDC/workload identity outside the archive. Do not place credentials in Terraform files or tfvars.

## API

- `GET /api/iac/catalogue` returns provider capabilities and module source paths.
- `POST /api/iac/configurations/generate` creates the existing network-baseline package.
- `POST /api/iac/modules/export` creates a ZIP from `provider`, `environment`, `projectName`, `region` and `selectedModules`.
- `POST /api/iac/plans/validate` validates the currently supported network-baseline plan contract.

The export response includes the file manifest, Base64 ZIP, SHA-256, selected module IDs and explicit `not-run` / `not-deployed` status. It does not claim the selected modules have passed Terraform validation. The API container includes the pinned submodule at `/opt/terraform-iac`; initialize submodules before building:

```bash
git submodule update --init --recursive
docker compose up -d --build api web
```

## Capability and safety status

| Capability | Status |
| --- | --- |
| 51 provider module source directories | Integrated and selectable for export |
| Module source ZIP with bootstrap/environment templates | Implemented; Terraform validation pending |
| Network-baseline generation | Implemented with input validation |
| Terraform format/init/validate for generated exports | Not run by the export API |
| Remote state backend provisioning | Not implemented; operator must provision separately |
| Plan approval, apply, destroy, inventory, drift and cost estimate | Not implemented |
| Cloud credentials in API/export | Not accepted or included |

The imported Terraform CI workflow checks formatting and validates the pinned source tree. Source presence and successful ZIP generation are not evidence that every module is independently plan-ready or production-ready. Validate selected exports in an isolated environment, review module-specific required inputs and outputs, and obtain approvals before any separately managed deployment.

## Complete provider source validation (internal only)

The export generator can also assemble all source modules for one provider when the complete module set is selected. In that package, the original provider root is preserved at `terraform-iac/providers/<provider>/`, including its original `main.tf`, typed `variables.tf`, `provider.tf`, `backend.tf`, `versions.tf`, four environment `.tfvars.example` files and every module directory. The complete provider archive excludes the generated demo bootstrap scaffold; its authoritative root is the preserved source at `providers/<provider>/`.

The `infrastructure-provider-export-validation` GitHub Actions workflow generates Azure (19 modules), AWS (16) and Google Cloud (16) archives from the pinned submodule revision `9edf5fb13b0fcd230f8dad406320202f513da6c6`, extracts each exact ZIP, and runs `terraform fmt -check -recursive`, `terraform init -backend=false` and `terraform validate` against each provider root and module. It also checks environment example syntax/format parsing and writes a `VALIDATION_REPORT.md` into the CI artifact. No plan, apply, destroy, cloud credentials or cloud API calls are used.

This internal validation path does not expose the full provider ZIP to customers. During the free-only Enginexa MVP, the customer-facing endpoint remains the authenticated three-module demo export; the full provider bundle endpoint remains unavailable and no checkout/payment flow is enabled. A generated archive is not considered validated until this workflow passes.
