# AWS Marketplace infrastructure (ap-south-1)

This Terraform root is a local implementation awaiting account-context validation. No AWS resources have been created. The owner has accepted the scenario estimates and selected small-launch as the initial operating model; see `tools/aws_monthly_cost_estimate.py` and `AWS_PRODUCTION_DEPLOYMENT_REPORT.md`. Do not plan or apply until the AWS account, OIDC role, encrypted remote state, and protected production environment are configured and verified.

## Request and storage path

```text
Browser --HTTPS--> AWS Amplify Hosting (Next.js 15 SSR/API routes)
                         |
                         `--> API Gateway HTTP API --> .NET 10 Lambda
                                                           |--> private RDS PostgreSQL
                                                           |--> private S3 artifact bucket
                                                           `--> Secrets Manager interface endpoint
```

Amplify supplies managed frontend delivery, so this stack does not create a second CloudFront distribution or frontend S3 origin. Amplify currently supports the application's Next.js version and server rendering/API routes; it does not support streaming responses or Edge API routes. The source scan found no explicit use of those unsupported features. Local TypeScript and production builds pass; Playwright could not run browser cases because its Chromium executable is missing, and Amplify-hosted compatibility remains unverified.

The database is Single-AZ `db.t4g.micro`, 20 GiB gp3, encrypted and private, with seven-day automated backups and deletion protection. The API Lambda is concurrency-bounded and uses IAM database authentication. The Secrets Manager secret contains no Terraform-managed value; set its value out-of-band after provisioning. The API can only read this signing-key secret. A Secrets Manager interface endpoint ENI is configured in both private AZs for endpoint availability and both hourly charges plus data processing are included in the estimate. The artifact bucket is private, versioned, TLS-only and encrypted; its gateway endpoint is limited to that bucket. No NAT Gateway is configured.

## Local artifact migration

The migration utility is dry-run by default and never deletes or changes source files. It copies `uploads/` to `candidate/`, `validated/` to `validated/`, and `delivery-products/` to `published/`, preserving database-relative paths in its report. It checks SHA-256, uses conditional writes, verifies existing objects before treating reruns as successful, and fails on content conflicts.

```sh
python3 -m pip install -r tools/requirements-aws-migration.txt
python3 tools/migrate_artifacts_to_s3.py \
  --artifact-root ./artifacts \
  --bucket YOUR_PRIVATE_ARTIFACT_BUCKET \
  --report ./artifact-migration-dry-run.json
```

The command above performs only a local inventory and writes a report. Actual S3 writes require the separate explicit `--execute` flag and AWS credentials; it has **not** been run. Review the dry-run report and the destination lifecycle, access policy, versioning, and database path mapping before any approved migration. Keep the source intact until a separately authorized recovery and cutover plan is completed.

## Important readiness limits

- `platform_app` bootstrap and database migrations are not implemented or verified against disposable PostgreSQL. The master credential is never exposed to the API, but a separate migration identity and runnable migration path are still required.
- Production OIDC login/registration remains disabled. A signing secret does not replace identity-provider integration.
- The ClamAV and Product Factory worker deployment/invocation paths are not yet implemented end-to-end. Approval must remain fail-closed when current hash-bound scan evidence is missing.
- Protected staging/production deployment, immutable release packaging, migration preflight, smoke tests and rollback workflows have not been verified. Amplify automatic production builds are disabled; a protected workflow must explicitly start an Amplify job after review.
- The API Gateway endpoint is public. Application authentication, authorization, rate limits, CORS and upload controls require release-level validation.
- Single-AZ RDS does not provide database high availability. The configured backup policy is not a proven recovery plan until a restore is exercised.
- Budgets and alerts notify; they do not cap charges. The approved small-launch model is about $59.19/month including GST planning; the high-usage scenario is about $129.26 and is not a guaranteed bill ceiling.

## Bootstrap and review

Use encrypted remote state and locking configured outside this root. Do not store cloud credentials, secret values, state files, or plan artifacts containing credentials in the repository. The `github_access_token` variable is only for the initial Amplify repository connection; never put its value in a saved plan. Configure GitHub OIDC with exact repository and protected `production` environment trust, named reviewers, and only the required `main` branch. The owner has authorized the accepted AWS deployment strategy; the actual account/role and state are not available in this workstation, and technical deployment workflows remain incomplete, so no plan/apply/deployment has run.

Check current AWS account, region, service quotas, engine availability, prices and tax treatment before provisioning. `terraform fmt`, `init`, `validate`, Checkov, AWS integration tests, production build and browser checks remain unverified in the current environment.
