# Azure DevOps Pipeline Variable Search

PowerShell 7 read-only tool to locate an exact variable name or regular-expression match in Azure DevOps Services projects, build definitions, and variable groups. Optional repository inspection checks the YAML file named by each discovered YAML pipeline definition. It records which resources could not be inspected and never writes to Azure DevOps.

**Current maturity: private, unpublished package-validated candidate.** Pester fixture tests and PSScriptAnalyzer have run locally under the versions recorded in `PRODUCT.json`. No external Azure DevOps organization or remote CI run has been used; malware scanning is not configured. These limits are shown in the machine-readable acceptance report.

## Quick start

```powershell
# Inject ADO_ACCESS_TOKEN from a secure identity provider before launching PowerShell.
pwsh ./Search-AdoPipelineVariables.ps1 -Operation execute `
  -Organization 'https://dev.azure.com/example' -SearchTerm 'MY_VARIABLE' `
  -AuthMode environment-token -OutputFormat json -OutputPath ./report.json
```

For Azure Pipelines, use a Microsoft Entra workload identity federation service connection for Azure DevOps resources and obtain a short-lived DevOps resource token through the Azure CLI in that authenticated job. For a secure local fallback, set `ADO_PAT` in a secret manager and use `-AuthMode pat`. Never put token values in arguments, config files, logs, or reports.

See [INSTALLATION.md](INSTALLATION.md), [CONFIGURATION.md](CONFIGURATION.md), [USAGE.md](USAGE.md), [SECURITY.md](SECURITY.md), [architecture](docs/architecture.md), and the [operations runbook](docs/operations-runbook.md).

## Search coverage

By default the tool discovers projects visible to the identity, lists each project's classic and YAML build definitions, reports queue status when available, inspects definition variable names and associations, and lists project variable groups. `projects` selects project names; `repositories` selects repository names or IDs and `yamlPaths` selects exact configured YAML paths when optional repository inspection is enabled. Filtered resources are counted separately from incomplete scans. It does not read variable values for searching. Azure DevOps may return secret metadata; only the variable name and a `secret-metadata-only` visibility flag can appear in results. The supported Build Definitions list API does not expose soft-deleted definitions; they are not searched.

Optional YAML search fetches only each YAML definition's configured path on its repository's default branch. It searches common Azure Pipelines macro/template/runtime reference spellings and variable definitions. It does not crawl every repository file, fully resolve templates, inspect classic release pipelines, expand runtime expressions, access Key Vault values, or find resources hidden by permissions. These exclusions are included in every report. A scan with request failures is partial or failed, never silently complete.

## License and release

MIT. This is a private tested-candidate source package. It has not been externally authenticated, registered, approved, published, or deployed. Malware scanning is unavailable in the current environment.
