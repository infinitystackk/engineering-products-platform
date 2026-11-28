# Product Factory Launch Readiness

**Classification: local development preview only; not launch-ready.**

| Area | State | Evidence / remaining work |
|---|---|---|
| Public research | Implemented | GitHub issue search adapter; live availability and rate limits vary |
| Persistence and tenant scoping | Implemented in model/service | Migration is additive; migration application and multi-tenant API tests remain to verify |
| Validation / scoring | Partial | Rule-based evidence count and operator-entered weighted scores |
| AI / nine-agent orchestration | Not implemented | Provider unconfigured; no agents or durable orchestrator |
| Product build | Partial | One repository-owned fixed template only; no OS sandbox for arbitrary code |
| Tests / package inspection | Implemented for template | Four template tests and existing archive inspection; no independent security scan |
| Draft listing | Partial | Local private record and artifact; audited submission to PendingApproval; no approve/reject decision or catalogue visibility |
| Marketplace / payment / download | Not implemented | No public product lifecycle from this feature |
| Scheduler / operations | Not implemented | No recurring worker, alerting, retry queue, resource quotas |
| Production | Blocked by scope | No deployment or push is authorized in the current mission |

