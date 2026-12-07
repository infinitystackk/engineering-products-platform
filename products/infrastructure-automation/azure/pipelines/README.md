# Protected Azure infrastructure pipelines

Use a private repository and private evidence storage. Binary Terraform plans can contain sensitive values and provider configuration. Do not publish or send raw plans, Terraform JSON, connection strings or vault data in PRs. Assign read access to authorized reviewers only. Each runner needs Terraform 1.11.4, Python 3.11 or newer, and access to private Azure endpoints. Validation runners additionally need Trivy. No apply occurs for ordinary pushes or pull requests.

## Input contract

Populate and review environment-specific files at `azure/environments/ENV/STACK.tfvars.json` and `azure/environments/ENV/STACK.backend.hcl`, where ENV is `dev`, `test`, `staging` or `prod`. The tfvars must include the exact environment, tenant and subscription values for the scoped runtime identity. Keep secret values in customer secret management. Backend HCL contains only `resource_group_name`, `storage_account_name`, `container_name = "terraform-ENV"` and `key = "STACK.tfstate"`. Each enabled stack needs its own AzureRM backend declaration and lock file. The supported stacks are foundation, application-platform, container-platform, data-platform and integration-platform.

Use feature branches and required PR checks on protected `main`. Promote configuration from development through test and staging before production. Never copy an environment's binary plan or state into another. Pin the deployment checkout to the exact commit.

## GitHub Actions

Copy the two YAML files under `github-actions/` into the customer repository's `.github/workflows/`. Set protected, main-only environments named `infra-plan-ENV` and `infra-apply-ENV`. Configure exact Entra federated bindings and the environment-scoped `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, and `AZURE_SUBSCRIPTION_ID` variables. Require environment approval on every apply, and restrict runners labeled `azure-private` to this private repository. Runner host and branch maintainers form the trust boundary.

1. Manually select **Azure infrastructure reviewed release** with `operation=plan`, `target=ENV`, `stack=STACK`, and leave apply inputs blank. The sanitized receipt fingerprint is in the run log and the restricted artifact lasts one day.
2. Inspect the exact plan privately using Terraform 1.11.4 and the locked provider. Read the `receipt.json` and compare its SHA-256 with the plan run before separate apply authorization. Do not pass a plan from a different checkout or environment.
3. Manually start `operation=apply` with the same target/stack, `plan_run=<reviewed run ID>` and `approved_receipt_sha256=<reviewed receipt SHA-256>`. A reviewer who did not dispatch the run approves its environment with the exact comment `receipt:<reviewed receipt SHA-256>`. Enable **Prevent self-review** in each apply environment. The job verifies GitHub's recorded approval and compares numeric account IDs before reading the plan. It denies retries because the approval history is recorded against the run ID. If another apply is appropriate, inspect state first and use a fresh run with independent approval. The job denies apply when the approval API is unavailable or no matching review was recorded.
4. After successful apply the workflow runs a normal read-only Azure Terraform plan and requires zero proposed changes. Follow the stack's workload/service checks afterward. For a separate read-only comparison use `operation=drift` with empty apply inputs.

## Azure DevOps

Register `validate.yml`, `plan.yml` and `apply.yml` as separate YAML pipelines in the same private project. Configure validation as a protected branch build policy. Use the separate `azure-validate` pool for pull requests. Supply disposable Linux validation agents with Bash, Python, Terraform 1.11.4 and Trivy, with no Azure credentials, deployment service connections, or routes to private infrastructure. Restrict use of the private `azure-private` agent pool to the plan and apply pipelines in Azure DevOps pool permissions. Do not grant access to all pipelines. Restrict environment deployments to protected main. Register the federated service connections named `infra-plan-ENV` and `infra-apply-ENV` and authorize them only for their respective pipelines. Set protected pipeline variables `InfrastructurePlanPipelineId` to the known planning definition ID and `InfrastructureApprovers` to the independent reviewer group. Configure branch control and an exclusive lock on each apply environment. Require access to plan artifacts for reviewers and set short pipeline-artifact retention.

1. Run the plan pipeline with `operation=plan`, `target=ENV`, and `stack=STACK` on protected `main`. Privately review its artifact and receipt SHA-256, as for GitHub Actions.
2. Run the apply pipeline from the exact plan commit with the same target/stack and `planRun=<reviewed run ID>`, `receiptSha256=<reviewed receipt SHA-256>`. The server-side manual review must approve within one hour. The run rejects timeout, self-approval, missing reviewer configuration, and changed artifacts.
3. Verify that the post-apply read-only plan converged and execute the documented stack-specific health checks. Run the plan pipeline with `operation=drift` for later comparisons.

## Failure and recovery

The guarded deployment path refuses incomplete or drifted plans, changes to workspace/configuration fingerprints, and plans containing deletion, replacement, imports, moved or deposed state. After an apply error or post-apply validation error, stop and inspect existing state and Azure inventory. A verification failure does not mean the apply rolled back. Always produce a fresh plan after a reviewed recovery change. Never force-unlock merely because a prior workflow ended.

Imports, state recovery, and teardown are intentionally separate, manually reviewed operations. Do not send a destroy plan to these pipelines. To retire an explicitly disposable nonproduction stack, obtain independent approval of ownership and the exact destroy plan, protect shared state, and use the customer's controlled operations path. No one-click production destroy is supplied. No hosted pipeline or Azure apply was run in local package acceptance.
