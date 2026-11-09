# DataOps deployment setup

This guide configures the checked-in GitHub Actions and Azure DevOps deployment pipelines. Both pipelines default to Terraform plan; apply is an explicit operation. Neither pipeline supports destroy.

## Before the first run

1. Create the cloud-native Terraform state backend separately. The DataOps modules cannot create the backend they need to initialize themselves.
2. Create a deployment target in the DataOps workspace for the project, provider, CI provider and environment. Copy its exact state key and OIDC issuer, subject and audience into the matching CI environment/variable group.
3. Create a bootstrap identity for the first Terraform run. The workload identity role/identity created by the module is not available until after the first apply.
4. Scope the bootstrap identity to the required state backend and provider resources only.
5. Protect production CI environments with required reviewers and checks before allowing apply.

The deployment-target API records metadata; it does not create the cloud OIDC provider, bootstrap identity, remote-state backend or cloud resources.

## GitHub Actions

Run Actions > DataOps multi-cloud deployment. Select provider, protected environment and operation. Configure the following variables in each GitHub Environment.

Common variables:
- DATAOPS_STATE_KEY — exact state key copied from the DataOps deployment target.
- DATAOPS_OIDC_ISSUER — exact issuer copied from the target.
- DATAOPS_OIDC_SUBJECT — exact, non-wildcard subject copied from the target.
- DATAOPS_OIDC_AUDIENCE — exact audience copied from the target.

AWS environment variables:
- DATAOPS_AWS_REGION, DATAOPS_AWS_STATE_BUCKET, DATAOPS_AWS_BUCKET_NAME, DATAOPS_AWS_GLUE_DATABASE_NAME, DATAOPS_AWS_OIDC_PROVIDER_ARN.
- Secret DATAOPS_AWS_BOOTSTRAP_ROLE_ARN.
- The AWS account must already contain the IAM OIDC provider whose ARN is supplied. GitHub Actions uses audience sts.amazonaws.com; Azure DevOps uses api://AzureADTokenExchange.

Azure environment variables:
- DATAOPS_AZURE_BOOTSTRAP_CLIENT_ID, DATAOPS_AZURE_TENANT_ID, DATAOPS_AZURE_SUBSCRIPTION_ID.
- DATAOPS_AZURE_RESOURCE_GROUP, DATAOPS_AZURE_LOCATION, DATAOPS_AZURE_STORAGE_ACCOUNT, DATAOPS_AZURE_DATA_FACTORY, DATAOPS_AZURE_CONTAINER, DATAOPS_AZURE_IDENTITY.
- DATAOPS_AZURE_STATE_RESOURCE_GROUP, DATAOPS_AZURE_STATE_ACCOUNT, DATAOPS_AZURE_STATE_CONTAINER.

GCP environment variables:
- DATAOPS_GCP_PROJECT_ID, DATAOPS_GCP_REGION, DATAOPS_GCP_BUCKET_NAME, DATAOPS_GCP_DATASET_ID.
- DATAOPS_GCP_WIF_POOL, DATAOPS_GCP_WIF_PROVIDER_ID, DATAOPS_GCP_SERVICE_ACCOUNT_ID.
- DATAOPS_GCP_STATE_BUCKET.
- DATAOPS_GCP_BOOTSTRAP_WIF_PROVIDER, DATAOPS_GCP_BOOTSTRAP_SERVICE_ACCOUNT.

The bootstrap role/service principal/service account and its trust must exist before the first run. For GCP, the bootstrap WIF provider is separate from the provider that the root module creates.

## Azure DevOps

Install these Azure DevOps extensions:
- Terraform Installer task (TerraformInstaller@1).
- AWS Toolkit for Azure DevOps (AWSShellScript@1).

Create a variable group named dataops-development, dataops-test, dataops-staging or dataops-production for each environment. Add the common values above as pipeline variables, plus the provider-specific variables listed below.

Provider-specific pipeline variables:
- AWS: DATAOPS_AWS_SERVICE_CONNECTION, DATAOPS_AWS_REGION, DATAOPS_AWS_STATE_BUCKET, TF_VAR_region, TF_VAR_bucket_name, TF_VAR_glue_database_name, TF_VAR_oidc_provider_arn.
- Azure: DATAOPS_AZURE_SERVICE_CONNECTION, DATAOPS_AZURE_STATE_RESOURCE_GROUP, DATAOPS_AZURE_STATE_ACCOUNT, DATAOPS_AZURE_STATE_CONTAINER, TF_VAR_resource_group_name, TF_VAR_location, TF_VAR_storage_account_name, TF_VAR_data_factory_name, TF_VAR_container_name, TF_VAR_identity_name.
- GCP: DATAOPS_GCP_OIDC_SERVICE_CONNECTION, DATAOPS_GCP_POOL_PROJECT_NUMBER, DATAOPS_GCP_WIF_POOL, DATAOPS_GCP_WIF_PROVIDER_ID, DATAOPS_GCP_SERVICE_ACCOUNT_EMAIL, DATAOPS_GCP_STATE_BUCKET, TF_VAR_project_id, TF_VAR_region, TF_VAR_bucket_name, TF_VAR_dataset_id, TF_VAR_workload_identity_pool_id, TF_VAR_workload_identity_provider_id, TF_VAR_service_account_id.

Set TF_VAR_oidc_issuer, TF_VAR_oidc_subject and TF_VAR_oidc_audience to the exact values from the deployment target in each variable group.

Configure service connections:
- Azure: an Azure Resource Manager service connection using Microsoft Entra workload identity federation. Limit its subscription/resource-group scope.
- AWS: an AWS Toolkit service connection using Azure DevOps workload identity federation (legacy vstoken.dev.azure.com issuer) with audience api://AzureADTokenExchange; do not use access keys. Microsoft deprecated this issuer on July 1, 2026 and plans to retire it on July 1, 2027. Use an existing legacy connection only as a migration bridge; migrate this path before retirement.
- GCP: an Azure Resource Manager service connection using the current Microsoft Entra issuer, used only to obtain the Azure DevOps ID token for Google Workload Identity Federation. The Google provider must trust the exact issuer, immutable service-connection subject and fixed audience fb60f99c-7a34-4190-8149-302f77469936. The pipeline maps the service-connection suffix after /sc/ to Google's subject field. Reduce/remove unnecessary Azure role assignments on this connection.

Create Azure DevOps Environments named dataops-development, dataops-test, dataops-staging and dataops-production. Add approvals/checks to staging and production; in particular, require human approval for dataops-production. The deployment job is bound to the selected environment, so its checks gate plan/apply.

Queue products/dataops/azure-pipelines.yml manually with provider, environment and operation. The default operation is plan. Select apply only after reviewing the plan and confirming the protected environment checks are active.

## State backend requirements

- AWS S3: versioning, encryption, and native state locking (the workflow uses S3 lockfiles).
- Azure Blob: versioning/soft delete and Azure AD data-plane authorization for the state container.
- GCS: object versioning and IAM-only access.
- Use the target's tenant/project/provider/environment-specific key. Never reuse a state key across tenants, projects, providers or environments.
- Never commit tfvars, credentials, state files or plan files.

## Production boundary

The workflows can create paid cloud resources when an authorized operator chooses apply. The DataOps API never launches Terraform. The current Azure storage module still enables public network access for initial connectivity; add approved private endpoints/network rules before production. The modules are foundational and do not create a complete private enterprise network.
