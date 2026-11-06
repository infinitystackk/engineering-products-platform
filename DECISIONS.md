# Architecture Decision Records

This file records decisions that materially affect architecture or delivery. Add new decisions rather than silently rewriting accepted constraints.

## ADR-0001: Start with a modular monolith
- Status: Accepted
- Date: 2026-11-06
- Context: The platform is an early-stage marketplace and should avoid the operational cost of premature service decomposition.
- Decision: Build one logically modular platform application. Keep module boundaries explicit and split deployables only when supported by operational or scaling evidence.
- Consequences: Simpler local development and deployment; module boundaries and dependency direction must be enforced through code organization and tests.

## ADR-0002: Prefer free and open-source tooling initially
- Status: Accepted
- Date: 2026-11-06
- Context: Minimize recurring operating and AI costs during initial development.
- Decision: Prefer free/open-source tools and local development. Do not create paid infrastructure without explicit approval.
- Consequences: Initial workflows should run locally or on available free tiers; document any unavoidable paid dependency before adoption.

## ADR-0003: Keep payments in sandbox until explicit approval
- Status: Accepted
- Date: 2026-11-06
- Context: Payment activation has financial and compliance implications.
- Decision: Implement provider abstractions and sandbox flows first. Do not activate live payments without explicit owner approval.
- Consequences: Production credentials and live payment activation are out of scope for unattended development.

## ADR-0004: Product builds are untrusted workloads
- Status: Accepted
- Date: 2026-11-06
- Context: The Product Factory will build packages from multiple languages and potentially external product repositories.
- Decision: Use command allowlists, timeouts, isolated build environments, dependency and secret scanning, and no production credentials in build jobs.
- Consequences: Product Factory execution design must treat all product content and build scripts as untrusted.
