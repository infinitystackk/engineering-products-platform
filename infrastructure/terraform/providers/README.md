# Provider-native Terraform modules

The `network-baseline` modules are deliberately separate for Azure, AWS and Google Cloud. They expose a small capability output contract (`network_id`, `subnet_ids`) while preserving provider-native resource models.

## Security and operation
- Modules do not configure backend state. Environment root modules must configure remote encrypted state and locking.
- Authenticate with provider-supported OIDC/workload identity; do not pass static credentials through variables.
- Pin provider major versions and commit reviewed lockfiles from controlled CI.
- Run `terraform fmt -check`, `terraform validate`, security scanning and policy evaluation before plan review.
- Use separate environment roots and state keys; apply only from protected deployment environments with scoped RBAC and human approval.
- These modules have not been applied to cloud accounts in this repository. No live resources are claimed.
