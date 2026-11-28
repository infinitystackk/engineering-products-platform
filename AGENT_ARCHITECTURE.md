# Agent Architecture

## Implemented boundary

`ProductFactoryWorkflowService` is a modular-monolith application service. It coordinates tenant-scoped persistence and calls a replaceable public issue research interface. `GitHubIssueResearchSource` is a bounded HTTP adapter. Operator validation, scoring and solution authorship are recorded as deterministic local executions; these are not AI agents. Product building is separately allowlisted to one reviewed template.

The API requires a tenant-admin session, derives tenant identity from the signed claim, limits research/build endpoints, and does not forward research content to a model provider. Structured request/response contracts and persisted JSON run records are used. Research records and source strings are untrusted data.

## Planned modules

Provider-independent model adapter, orchestrator, durable job queue, retry/cancellation rules, scheduler, alternatives adapter, architecture task planning, independent test/security workers, budget enforcement, approval policy and audit integration. No background worker or agent-to-agent prompt pipeline currently runs.

## Security limits

The fixed template runner clears inherited environment variables, sets a temporary tenant workspace, invokes no shell, has a 30-second timeout, and has no production credentials. This is a process boundary, not OS isolation. Never extend it to execute tenant or research supplied code without an actual sandbox and command/dependency policy.

