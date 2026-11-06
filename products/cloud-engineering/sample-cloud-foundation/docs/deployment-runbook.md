# Deployment runbook

1. Confirm the target account, subscription, or project and environment.
2. Review the proposed infrastructure change and its plan output.
3. Verify identity permissions, network policy, encryption, and backup settings.
4. Apply only from an approved CI workflow and a protected environment.
5. Run service health checks and a basic application smoke test.
6. Record the release identifier, operator, change reference, and outcome.
7. If health checks fail, stop rollout and follow the environment-specific rollback plan.

Never store secrets in source control or this reference package.
