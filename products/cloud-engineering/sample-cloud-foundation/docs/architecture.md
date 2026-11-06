# Reference architecture

## Environments

Use separate development, staging, and production environments. Keep state, credentials, and network boundaries separate.

## Core building blocks

- Identity: central identity provider, MFA, least-privilege roles.
- Network: segmented application and data subnets, controlled egress.
- Compute: immutable application images and managed compute where practical.
- Data: private database endpoints, encryption at rest, tested backups.
- Observability: centralized logs, metrics, traces, and actionable alerts.
- Delivery: reviewed infrastructure changes, automated validation, staged rollout.

## Trust boundaries

Treat CI runners, deployment identities, application workloads, and data services as separate trust zones. Prefer short-lived workload identity over long-lived access keys.
