# Contributing

## Workflow
1. Branch from `develop` using `feature/<short-description>`, `fix/<short-description>`, or `docs/<short-description>`.
2. Keep changes focused and preserve existing behavior.
3. Add tests for changed behavior and update relevant documentation.
4. Run the checks relevant to the changed area; record commands and outcomes.
5. Open a pull request to `develop` with purpose, implementation notes, tests, risks, and follow-up work.

## Commit messages
Use Conventional Commits:
- `feat(scope): add capability`
- `fix(scope): correct behavior`
- `docs(scope): update guidance`
- `test(scope): add coverage`
- `build(scope): update tooling`
- `ci(scope): update automation`

## Quality expectations
- Validate inputs at system boundaries.
- Keep secrets and personal data out of logs.
- Prefer small, reviewable changes.
- Do not disable checks to make a pipeline green.
- Document any intentional limitation or deferred requirement.
