# Deployment

## Local Development demo

Requirements: Docker Compose v2, .NET 10 SDK for worker/migration image builds, Node dependencies for local frontend development, and a local-only PostgreSQL password.

```sh
make setup
# Edit .env and replace the local placeholder password. Do not put real credentials in the repository.
make compose-config
make demo-up
make demo-ps
curl --fail http://127.0.0.1:8080/health/live
curl --fail http://127.0.0.1:8080/health/ready
```

The demo stack runs explicit migrations before API start and seeds the sample plus the five existing candidates. The API and worker target the same Compose `db` service and database. Candidate listings remain unpublished. Owner uploads use the local `artifacts/uploads` bind mount. Do not use this local directory as a production artifact store.

The root Azure DevOps pipeline's development stage now fails explicitly after validation until an approved provider, deployment target, and deploy task are configured. It is not a working deployment pipeline.

Stop while preserving the PostgreSQL volume:

```sh
make demo-down
```

## Historical AWS/GCP $0 assessment — 2026-11-26 (superseded by approved AWS milestone)

**Status: `BLOCKED_BY_COST_REQUIREMENT`.** No AWS or Google Cloud project/credentials are available on this workstation, and no provider meets the complete, India-near, persistent PostgreSQL + private artifact-storage + hard-$0 requirements using only that provider's perpetual free tier. No deployment infrastructure was generated or provisioned. Azure is out of scope for this decision.

### Google Cloud evaluation (preferred candidate, not selected)

Cloud Run can host the current Next.js and .NET containers, including bounded Cloud Run Jobs for supported one-shot worker operations. In `asia-south1` (Mumbai), Cloud Run is listed as Tier 1. Request-based free usage is 180,000 vCPU-seconds, 360,000 GiB-seconds and 2 million requests per billing account each month; Cloud Run Jobs have separate free compute quotas. These are allowances, not spend caps. Cloud Run requires a billing account, and usage above free allowances is billable.

Other current free allowances include Artifact Registry 0.5 GB/month, Secret Manager 6 active versions and 10,000 accesses/month, and Cloud Logging the first 50 GiB/project/month. Cloud Storage's 5 GB-month free storage allowance is restricted to `us-east1`, `us-west1`, and `us-central1`; it does not cover an India bucket. Cloud SQL for PostgreSQL has no perpetual always-free instance tier; the Cloud SQL trial/Google credits are temporary and excluded from this $0 decision. A database in another region/provider also introduces network transfer and latency costs.

### AWS alternative

AWS's current Free account plan is a time-limited proof-of-concept plan: up to six months or until its credits are exhausted, after which the account closes unless upgraded. RDS/Aurora PostgreSQL eligibility under this plan is also temporary. It does not satisfy the no-expiry/no-upgrade requirement, so no AWS production stack is selected.

### Separate external PostgreSQL/object-storage option (owner authorized evaluation)

Neon Free currently advertises PostgreSQL up to 1 GB per project, 100 CU-hours/project/month, 5 GB of S3-compatible object storage and 5 GB public network transfer. Its free plan is designated for prototypes, side projects and small teams; the plan includes one manual snapshot, limited six-hour instant recovery, and no uptime SLA. Its nearest listed region to India is Singapore (`aws-ap-southeast-1`); there is no India region. Neon is an independent third party, not AWS/GCP. Creating a Neon project, placing application data there, or making it the artifact store was authorized by the owner on 2026-11-26. Calls between Cloud Run and a Singapore Neon project can incur Google Cloud egress/transfer charges; therefore this pairing cannot be represented as guaranteed $0. Neon evaluation is authorized; no project has been configured or connected.

### Cost and safety conclusion

Cloud free quotas and budget notifications do not stop overages. This app has request-driven public routes, database traffic, uploads/downloads, jobs, image storage, and logs. Provider account/project billing state, regional eligibility, and free-quota consumption cannot be verified locally because `gcloud`, `aws`, Terraform, Docker, and both providers' local credential files are absent. No free-trial credits are assumed; no domain, paid upgrade, or resource is authorized. A $0 budget alert is not a hard ceiling.

Because the provider, persistent database and private artifact-storage combination is unresolved, the deployment stages remain fail-closed. The API's current `ProductArtifactStorage` writes to local paths; it has no GCS/S3 adapter. Cloud Run local storage cannot be used for package persistence. Existing production OIDC, role provisioning, signed/authorized artifact access, backup/restore validation, and deployment rollback must also be completed before a production release.

### Next decision

Neon is authorized as an external option, with its region, limits, recovery/SLA accepted for evaluation. The remaining decision is GCP network egress: find a verifiable cost-free deployment path or obtain explicit egress-budget approval. Until then, keep the marketplace local-only and do not provision AWS/GCP resources. A later approved implementation must add provider-specific infrastructure, least-privilege workload identity federation, private versioned artifact storage, cost-usage controls, protected deployment and teardown/recovery procedures, then validate them before any `apply`.

### Official pricing and region sources checked on 2026-11-26

- [Google Cloud Free Tier limits](https://cloud.google.com/free/docs/free-cloud-features)
- [Cloud Run pricing and free quotas](https://cloud.google.com/run/pricing)
- [Cloud Run region availability](https://cloud.google.com/run/docs/locations)
- [Cloud SQL for PostgreSQL pricing](https://cloud.google.com/sql/pricing)
- [Cloud Logging pricing and free allotment](https://cloud.google.com/stackdriver/pricing)
- [AWS Free plan eligibility and expiry](https://docs.aws.amazon.com/awsaccountbilling/latest/aboutv2/free-tier-plans.html)
- [Amazon RDS Free Tier terms](https://aws.amazon.com/rds/free/)
- [Neon Free plan quotas and intended use](https://neon.com/docs/introduction/plans)
- [Neon plan limits, restore, object storage and egress](https://neon.com/pricing)
- [Neon supported database regions](https://neon.com/docs/introduction/regions)


## Current AWS execution — 2026-11-27

AWS Mumbai (`ap-south-1`) is owner-selected. The owner accepted $44.46 very-low, $59.19 small-launch, and $129.26 high-usage planning scenarios including GST; small-launch is the initial operating model. The old $25 cap is superseded. Status: `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` and `BLOCKED_BY_TECHNICAL_FAILURE`; no AWS CLI/account role is available, and production technical gates remain. No resources were provisioned. See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md) and the [AWS Terraform module](infrastructure/terraform/providers/aws/marketplace/README.md).
