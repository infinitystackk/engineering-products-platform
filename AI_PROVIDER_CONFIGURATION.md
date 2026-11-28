# AI Provider Configuration

No AI provider adapter is implemented or configured. The dashboard reports `AI provider: not configured`; Product Factory executions use public GitHub search or deterministic local rules and record zero AI tokens and cost. No API key is required or accepted by this workflow.

Future work must add a provider-independent interface, structured output validation, secret-store-backed credentials, bounded timeouts/retries, rate and per-tenant cost budgets, data minimization, provider privacy controls, and explicit failure visibility. Do not place provider secrets in source control or send research/customer data to a model without an approved policy.

