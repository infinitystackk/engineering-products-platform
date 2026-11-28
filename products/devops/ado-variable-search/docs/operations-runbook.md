# Operations runbook

## Before a scan

1. Confirm organization and project filters; use `plan` to review the read-only scope.
2. Use an identity that has only the read permissions in `SECURITY.md`.
3. For YAML scanning, enable it explicitly and confirm Code Read on the pipeline repositories.
4. Inject a short-lived Entra token using a secure environment; don't put secrets in command-line arguments or config.
5. Select a new protected output path and retention period.

## Execute and interpret

Run `execute` and retain the JSON report. `COMPLETED` means all selected resource listings and requested inspections returned successfully. `PARTIALLY_COMPLETED` means at least one resource was skipped or errored. `FAILED` means organization/project discovery could not produce a useful scan. Review `errors`, `permissionFailures`, `apiErrors`, `incompleteScans`, and `resourcesSkipped`; a zero match count is not evidence that inaccessible or secret values are absent.

Exit code 2 is an incomplete scan and should not pass an audit gate that requires full coverage. Retry after fixing permissions or throttling; do not merge separate report counts without deduplication/evidence lineage. Protect reports as potentially sensitive metadata.

## Incident response

If a report is disclosed, follow the organization's classification process for project/pipeline metadata. This tool does not contain Azure DevOps tokens after process exit, but revoke/rotate the identity credential if exposure is suspected. Review Azure DevOps audit logs for the read identity. The tool does not trigger remediation or modify variables.

## Maintenance and upgrades

REST API versions are pinned to 7.1 in the module. Check Microsoft's current API compatibility notes before changing the version. Run PSScriptAnalyzer, Pester fixtures, configuration/manifest schema validation, package extraction, SBOM/hash validation and acceptance checks before creating a new semantic version. Re-verify the package from an extracted archive and update `VERSION` plus changelog; never alter an already distributed version's bytes.
