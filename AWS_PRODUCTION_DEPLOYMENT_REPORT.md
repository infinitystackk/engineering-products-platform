# AWS Production Deployment Milestone

**Status: `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` and `BLOCKED_BY_TECHNICAL_FAILURE`.** The owner accepted the planning scenarios and small-launch operating model. No AWS CLI, Terraform, Docker, configured account, or role credentials are available here, so no AWS account changes, provisioning, migration, or deployment occurred. The marketplace is not live.

**Assessment date:** 2026-11-27. **Region:** Mumbai (`ap-south-1`). **Initial operating model:** small launch, approximately USD 59.19/month including GST planning. **Upper planning reference:** USD 129.26/month for the documented high-usage scenario. This is a local implementation and planning estimate, not a saved AWS Pricing Calculator quote or guaranteed bill ceiling.

## Architecture implemented locally

- Next.js 15.5 application configured for AWS Amplify managed SSR/API route hosting. Amplify supplies managed delivery, so the Terraform stack no longer defines a duplicate CloudFront distribution. The source uses dynamic App Router pages and Node route handlers. AWS's current support matrix includes Next.js 15 SSR and API routes, but excludes streaming responses and Edge API routes; no explicit use of excluded features was found. Local typecheck and production build pass; browser execution and Amplify-hosted verification remain outstanding.
- ASP.NET Core .NET 10 API on API Gateway HTTP API and request-based Lambda. RDS IAM authentication and a periodic Npgsql token provider are present; the API Lambda's private networking is limited to PostgreSQL, S3 gateway, and Secrets Manager endpoint access.
- Private, encrypted, versioned S3 artifact storage with API-mediated authorization and short-lived presigned download links. Lifecycle cleanup is limited to candidate-tagged items. The API role has no object-delete permission.
- Single-AZ PostgreSQL `db.t4g.micro`, 20 GiB gp3, private subnets, encryption, seven-day backups and deletion protection. This is not high availability. The separately managed RDS master secret is not made available to the API.
- A dedicated JWT-signing secret is declared without a secret value in Terraform. API Lambda can read only that secret via a multi-AZ Secrets Manager interface endpoint. Both ENI hourly charges and endpoint processing are included below. The secret value must be supplied out-of-band after approved provisioning.
- S3 Gateway Endpoint, CloudWatch log retention/alarms, SNS notification configuration, AWS Budget, GitHub OIDC roles, and local artifact migration utility are defined. Budgets alert; they cannot hard-cap spend.

## Cost model

The reproducible model is `python3 tools/aws_monthly_cost_estimate.py`. It excludes introductory credits and counts the Amplify pricing rates, RDS, both Secrets Manager secrets, the interface endpoint, API, storage, transfer, alarms, logs and on-demand worker execution. It uses an 18% India GST planning allowance. The local model is an estimate, not a billing quote. Amplify's published pricing includes $0.01/build minute, $0.023/GB-month SSR storage, $0.15/GB data transfer, $0.30/million SSR requests and $0.20/GB-hour SSR compute. AWS PrivateLink interface endpoints are modeled at $0.01/hour per AZ ENI.

| Scenario | Assumed monthly usage | Subtotal before GST | GST allowance | Total |
|---|---|---:|---:|---:|
| Very low | 100k SSR + API requests; 5 GiB frontend transfer; 100 scans; 100 factory jobs | $37.67 | $6.78 | **$44.46** |
| Small launch | 500k SSR + API requests; 20 GiB frontend transfer; 500 scans; 500 factory jobs | $50.16 | $9.03 | **$59.19** |
| High usage | 2M SSR + API requests; 100 GiB frontend transfer; 1,000 scans; 1,000 factory jobs | $109.55 | $19.72 | **$129.26** |

The previous $24.53 estimate omitted Amplify SSR and Secrets Manager endpoint charges; it is superseded. The model includes two endpoint ENIs, one in each private AZ, at $0.01/endpoint-hour, plus interface endpoint data processing at $0.01/GB and scenario assumptions of 0.1/0.5/2 GiB monthly endpoint traffic. The small-launch scenario is the initial operating model. If a final plan adds costs beyond the $129.26 upper planning reference, disclose them before adding services/capacity. Also excluded or approximated: RDS CPU-credit surcharges, backup/final snapshot growth beyond included allowance, database I/O, S3 version growth, signature update downloads, higher log/transfer usage, currency conversion, and workload spikes. AWS Budgets notify and cannot hard-cap spend.

## Local migration utility

`tools/migrate_artifacts_to_s3.py` defaults to a dry run. It inventories only known artifact roots, maps them to candidate/validated/published prefixes, hashes sources, emits database path mappings and a report, and does not modify or delete source files. With explicit `--execute`, it conditionally creates objects and verifies SHA-256/size, treating identical existing objects as idempotent and refusing conflicting content. Unit tests use a fake S3 client. No live S3 execution has occurred.

Example dry run:

```sh
python3 tools/migrate_artifacts_to_s3.py --artifact-root ./artifacts \
  --bucket YOUR_PRIVATE_BUCKET --report ./artifact-migration.json
```

## Remaining launch blockers

1. **External AWS setup:** `aws`, `terraform`, `docker`, and `gh` are unavailable, and no verified AWS account/role can be checked. Install/configure the AWS CLI in `ap-south-1` using the account owner's approved SSO/profile or OIDC role (do not send credentials in chat), provide the exact repository and protected GitHub Environment, and create encrypted remote Terraform state with locking. Then verify identity using `aws sts get-caller-identity` and region before plan/deployment.
2. **Database:** no isolated disposable PostgreSQL migration/bootstrap run, `platform_app` creation/grants, or recovery restore has been verified. A dedicated migration identity and migration execution path remain incomplete.
3. **Identity:** production OIDC login/registration is not implemented. A JWT secret alone is insufficient.
4. **Workers:** ClamAV and Product Factory on-demand isolated Lambda/Fargate execution, invocation, evidence and failure handling are not connected end-to-end. Do not accept/publish packages without passing hash-bound current scan evidence.
5. **Release workflows:** no verified protected staging/production release, immutable artifact checks, migration preflight, smoke test or rollback path. Amplify automatic production builds are disabled; a protected workflow must explicitly start its main branch job after review.
6. **Validation:** Terraform, .NET restore/build, browser execution, AWS integration and recovery tests are unverified in this workstation. No AWS integration or recovery test ran.
7. **Account-specific setup:** no AWS credentials/project, GitHub OIDC role values, Amplify repository authorization, remote Terraform state, budget email confirmation, custom domain, or DNS are configured. No custom domain is needed for the initial Amplify-assigned URL.

## Validation state

- `npm run lint` and `npm run build` passed using installed dependencies; Next.js 15.5.29 emitted static and dynamic routes.
- `npm run test:e2e` ran, but 19 browser cases could not launch because the configured Playwright Chromium executable is not installed; one non-browser test passed. This does not verify browser behavior.
- `python3 -m unittest discover -s tools/tests -v`: 9 tests passed, including dry-run mapping, checksum verification, idempotency, conflict refusal against fake S3, and accepted-cost guard behavior.
- Python syntax checks and `git diff --check` passed. The cost workflow checks the accepted $129.26 upper planning reference; it no longer blocks on the superseded $25 target.
- `dotnet test ... --no-restore -m:1` failed to compile because restored AWS SDK references (`Amazon.*`, `IAmazonS3`) are absent. Earlier NuGet restore was blocked by feed/network resolution. No .NET or Lambda compatibility pass is claimed.
- Terraform and Docker are absent, so Terraform fmt/init/validate, Checkov, container packaging and AWS integration checks were not run. No AWS calls were made.

## References

- [Amplify Next.js SSR support](https://docs.aws.amazon.com/amplify/latest/userguide/ssr-amplify-support.html)
- [Amplify SSR feature limits](https://docs.aws.amazon.com/amplify/latest/userguide/ssr-supported-features.html)
- [Amplify Hosting pricing](https://aws.amazon.com/amplify/pricing/)
- [AWS PrivateLink pricing](https://aws.amazon.com/privatelink/pricing/)
- [AWS RDS PostgreSQL pricing](https://aws.amazon.com/rds/postgresql/pricing/)
- [AWS India GST and billing](https://aws.amazon.com/tax-help/india/)
- [AWS Lambda ASP.NET Core hosting](https://github.com/aws/aws-lambda-dotnet/tree/master/Libraries/src/Amazon.Lambda.AspNetCoreServer.Hosting)
- [AWS Pricing Calculator](https://calculator.aws/)
