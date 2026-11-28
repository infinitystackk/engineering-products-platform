# Production deployment

The current owner-selected target is AWS Mumbai (`ap-south-1`). The owner accepted the documented planning scenarios and selected small-launch ($59.19/month including GST planning) as the initial operating model, with $129.26/month as the upper scenario reference. Current status: `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` and `BLOCKED_BY_TECHNICAL_FAILURE`; no AWS resource has been provisioned.

Read the [AWS Production Deployment Report](../../AWS_PRODUCTION_DEPLOYMENT_REPORT.md) for the service-by-service estimate, tax assumptions, implementation evidence, remaining technical gaps, and official pricing sources. The deployment root is [`../terraform/providers/aws/marketplace`](../terraform/providers/aws/marketplace).

The latest brief accepts the $44.46 very-low, $59.19 small-launch and $129.26 high-usage planning scenarios; the former $25 guard is superseded. Configure and verify AWS account/region access, encrypted remote state and GitHub OIDC before planning. Database bootstrap/recovery, production identity, on-demand workers and protected deployment/rollback remain technical gates.

## Azure deployment implementation

The 2026-11-28 Azure deployment request adds a separate Terraform and GitHub Actions implementation for Azure. See the [Azure production runbook](../terraform/azure/README.md) for bootstrap, protected approval, provisioning, database migration and rollback. The AWS section above records the earlier AWS milestone.
