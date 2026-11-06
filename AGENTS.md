# Repository Agent Instructions

## Mission
Build a secure, maintainable modular-monolith marketplace for versioned downloadable engineering products. Follow the approved master specification in the project conversation.

## Required workflow
1. Read `IMPLEMENTATION_STATUS.md`, `NEXT_TASK.md`, and `DECISIONS.md` before starting work.
2. Inspect relevant code and preserve existing behavior.
3. Make the smallest coherent change.
4. Run focused formatting, build, and tests; then run broader checks when practical.
5. Fix failures rather than suppressing or disabling checks.
6. Update documentation and progress files with verified results.
7. Never claim an unrun test passed or an unverified operation succeeded.

## Architecture constraints
- Start as a modular monolith; do not introduce microservices without recorded evidence and an accepted decision.
- Keep domain logic independent of transport and persistence concerns where practical.
- Use explicit DTOs, validation, dependency injection, and consistent error handling.
- Keep secrets out of source control. Use environment configuration and secret stores.
- Prefer free/open-source dependencies and deterministic automation.
- Do not provision paid infrastructure, activate live payments, or deploy production without explicit owner approval.

## Security and product supply chain
- Treat product repositories and build inputs as untrusted.
- Product Factory execution must use command allowlists, timeouts, isolated environments, and no production credentials.
- Validate manifests against versioned schemas.
- Test the extracted distributable, not only the source workspace.
- Produce SHA-256 checksums and release evidence; generate an SBOM where supported.

## Change conventions
- Use Conventional Commits (for example, `feat(api): add catalogue contracts`).
- Use semantic versioning for released products.
- Add or update tests for behavior changes.
- Avoid empty placeholder files and unnecessary dependencies.
