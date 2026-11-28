# Architecture

## Current signal-analysis flow

```mermaid
flowchart LR
  Export[Authorized metric CSV export] --> Validate[Bounded schema and value validation]
  Validate --> Series[Group by service and metric]
  Series --> Score[Median and MAD outlier scoring]
  Score --> Correlate[Time-window incident grouping]
  Correlate --> Explain[Evidence-linked low-confidence leads]
  Explain --> Report[JSON report for human review]
```

The implementation is a single Python standard-library CLI. It has no persistence or network boundary. The grouped service with the earliest anomaly is a heuristic lead; it is not declared the root cause. Remediation is deliberately outside the executable boundary.

## Product target architecture

The repository-level product is intended to contain AIOps, MLOps, LLMOps, and DataOps solutions. Shared concerns should be consumed through explicit contracts: identity/secrets, package manifests, artifact storage, audit events, telemetry export, and policy. Provider-specific adapters must remain separate where AWS, Azure, and Google Cloud semantics differ. The current package implements none of those shared hosted services or cloud adapters.
