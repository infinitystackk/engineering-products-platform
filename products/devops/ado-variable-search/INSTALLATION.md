# Installation

## Requirements

- PowerShell 7.2 or newer.
- Azure DevOps Services organization. Azure DevOps Server is not claimed as supported.
- An identity already present in the target organization. Azure DevOps application identities require organization membership and Azure DevOps group/resource permissions; Entra app permissions alone do not grant project access.
- Pester 5.5+ is required for tests. PSScriptAnalyzer is used for CI linting.
- Azure CLI is optional when `authMode` is `azure-cli`.

The runtime module uses only PowerShell/.NET built-ins and makes HTTPS GET calls to Azure DevOps REST API 7.1. No install-time module is required to execute the search.

## Obtain the source or package

Run from an extracted copy of the candidate ZIP or from this directory:

```powershell
pwsh ./Search-AdoPipelineVariables.ps1 -Operation validate `
  -Organization contoso -SearchTerm 'APP_KEY' -AuthMode environment-token
```

Set the access token in the process environment through a secret manager. Never write it to the checked-out package or a configuration file.

## Tests

```powershell
Install-Module Pester -MinimumVersion 5.5.0 -Scope CurrentUser
Install-Module PSScriptAnalyzer -Scope CurrentUser
Invoke-ScriptAnalyzer -Path ./src/AdoVariableSearch.psm1,./Search-AdoPipelineVariables.ps1 -Severity Error,Warning
Invoke-Pester -Path ./tests -CI
```

Local execution of these commands has not been verified in this environment because `pwsh` is not installed. The package remains `IMPLEMENTED`, not `LOCALLY_TESTED` or `PACKAGE_VALIDATED`, until CI or another PowerShell 7 host supplies evidence.
