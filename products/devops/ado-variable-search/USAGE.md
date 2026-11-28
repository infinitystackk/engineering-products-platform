# Usage

## Operations

```powershell
# Validate inputs only; no API call
pwsh ./Search-AdoPipelineVariables.ps1 -Operation validate -Organization contoso -SearchTerm 'DB_PASSWORD'

# Read-only plan; no authentication or API call
pwsh ./Search-AdoPipelineVariables.ps1 -Operation plan -Organization contoso -SearchTerm 'DB_PASSWORD'

# Create a safe, credential-free config template (refuses overwrite)
pwsh ./Search-AdoPipelineVariables.ps1 -Operation configure -OutputPath ./ado-search.json

# Exact, case-insensitive match by default; JSON
pwsh ./Search-AdoPipelineVariables.ps1 -Operation execute -Organization contoso -SearchTerm 'DB_PASSWORD' -OutputPath ./matches.json

# Regex match, selected projects, CSV rows, plus JSON evidence report
pwsh ./Search-AdoPipelineVariables.ps1 -Operation execute -Organization contoso -Project Payments,Checkout `
  -SearchTerm '^(PAY|BILLING)_' -MatchMode pattern -OutputFormat csv `
  -OutputPath ./matches.csv -ReportPath ./scan-summary.json

# Opt in to reading configured pipeline YAML files (requires Code Read)
pwsh ./Search-AdoPipelineVariables.ps1 -Operation execute -Organization contoso `
  -SearchTerm 'API_TOKEN' -IncludeRepositoryYaml -AuthMode azure-cli

# Limit the optional YAML scan to exact repository IDs/names and configured paths
pwsh ./Search-AdoPipelineVariables.ps1 -Operation execute -Organization contoso `
  -SearchTerm 'API_TOKEN' -IncludeRepositoryYaml -Repository platform-infra `
  -YamlPath '/pipelines/azure-pipelines.yml'

# Verify report structure and its completeness status
pwsh ./Search-AdoPipelineVariables.ps1 -Operation verify -ReportPath ./scan-summary.json
```

An organization may be supplied as a name or canonical `https://dev.azure.com/{organization}` URL. Project filters are exact project names. Repository filters match exact names or IDs; YAML path filters match exact configured pipeline file paths (slash-normalized, case-insensitive). They apply only when optional repository YAML inspection is enabled. Filtered resources are counted separately and do not make a scan partial. Regex patterns use .NET regular expressions with a 250 ms match timeout. Default is exact, case-insensitive search.

## Exit codes

| Code | Meaning |
|---:|---|
| 0 | Validation succeeded or scan completed |
| 1 | Scan failed before useful discovery |
| 2 | Scan ran but one or more resources were inaccessible/uninspected |
| 3 | Invalid input, configuration, authentication setup or output operation |

The JSON report always has the completeness status, counters, match classifications, sanitized error categories, identity type, search criteria, and limitations. CSV output includes match rows only; use `-ReportPath` alongside CSV to retain scan completeness and execution metadata.
