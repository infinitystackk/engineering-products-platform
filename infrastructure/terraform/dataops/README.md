# DataOps cloud foundations

Provider roots create the initial data-platform foundation:

| Provider | Data lake | Catalogue / processing foundation | CI identity |
|---|---|---|---|
| AWS | Versioned S3 bucket encrypted with a customer-managed KMS key; public access blocked; TLS-only bucket policy | AWS Glue catalog database | IAM role trusts an existing OIDC provider with exact audience and subject |
| Azure | Versioned private Blob container, HTTPS-only storage, shared-key access disabled | Azure Data Factory | User-assigned managed identity with federated credential |
| GCP | Versioned GCS bucket, uniform access and public access prevention | BigQuery dataset | Workload Identity Federation pool/provider and scoped service account |

## State isolation

Each root uses its cloud-native Terraform backend (S3, Azure Blob, GCS). Bootstrap the backend separately before running terraform init. Use the API-generated DataOps state key:

dataops/{tenant-guid}/{project-guid}/{provider}/{environment}/terraform.tfstate

The backend storage account/bucket/container and lock/versioning settings must be created by a platform administrator. Never put state files, credentials, tfvars or plan files in source control. Enable backend encryption, versioning and native locking/lease semantics. Keep separate state keys for every tenant, project, provider and environment.

## Required cloud-owner inputs

- AWS: an existing IAM OIDC provider for the selected issuer, its ARN, exact audience/subject, and a dedicated account/region.
- Azure: an existing resource group, region, globally unique storage account/Data Factory/identity names, and exact issuer/subject/audience. The identity receives scoped Blob Data Contributor and Data Factory Contributor roles.
- GCP: project, region, unique bucket, dataset, workload identity pool/provider IDs, service account ID, and exact issuer/subject/audience.
- GitHub Actions or Azure DevOps must be configured to emit the exact issuer/subject registered in the target. The platform does not create repository/service-connection trust automatically.

## Security and execution boundary

The modules do not run automatically when a deployment target is registered. Review plans, apply through a protected CI environment, and require owner approval before creating paid cloud resources. Azure Storage public network access remains enabled for initial connectivity; restrict it with approved private endpoints/network rules before production. These roots are foundations, not a complete private enterprise data network.
