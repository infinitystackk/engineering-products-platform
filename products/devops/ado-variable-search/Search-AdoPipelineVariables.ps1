[CmdletBinding()]
param(
    [ValidateSet('validate', 'configure', 'plan', 'execute', 'verify')]
    [string]$Operation = 'execute',
    [string]$ConfigurationFile,
    [string]$Organization,
    [string[]]$Project,
    [string[]]$Repository,
    [string[]]$YamlPath,
    [string]$SearchTerm,
    [ValidateSet('exact', 'pattern')][string]$MatchMode,
    [switch]$CaseSensitive,
    [switch]$IncludeRepositoryYaml,
    [ValidateSet('environment-token', 'azure-cli', 'pat')][string]$AuthMode,
    [ValidateSet('json', 'csv')][string]$OutputFormat,
    [string]$OutputPath,
    [string]$ReportPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$modulePath = Join-Path $PSScriptRoot 'src/AdoVariableSearch.psm1'
Import-Module $modulePath -Force

function Get-EnvironmentConfiguration {
    $projects = @()
    $repositories = @()
    $yamlPaths = @()
    $rawProjects = [Environment]::GetEnvironmentVariable('ADO_PROJECTS')
    if ($rawProjects) { $projects = @($rawProjects -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }
    $rawRepositories = [Environment]::GetEnvironmentVariable('ADO_REPOSITORIES')
    if ($rawRepositories) { $repositories = @($rawRepositories -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }
    $rawYamlPaths = [Environment]::GetEnvironmentVariable('ADO_YAML_PATHS')
    if ($rawYamlPaths) { $yamlPaths = @($rawYamlPaths -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }
    return [ordered]@{
        organization = [Environment]::GetEnvironmentVariable('ADO_ORGANIZATION')
        projects = $projects
        repositories = $repositories
        yamlPaths = $yamlPaths
        searchTerm = [Environment]::GetEnvironmentVariable('ADO_SEARCH_TERM')
        matchMode = if ([Environment]::GetEnvironmentVariable('ADO_MATCH_MODE')) { [Environment]::GetEnvironmentVariable('ADO_MATCH_MODE') } else { 'exact' }
        caseSensitive = [Environment]::GetEnvironmentVariable('ADO_CASE_SENSITIVE') -eq 'true'
        includeRepositoryYaml = [Environment]::GetEnvironmentVariable('ADO_INCLUDE_REPOSITORY_YAML') -eq 'true'
        authMode = if ([Environment]::GetEnvironmentVariable('ADO_AUTH_MODE')) { [Environment]::GetEnvironmentVariable('ADO_AUTH_MODE') } else { 'environment-token' }
        outputFormat = if ([Environment]::GetEnvironmentVariable('ADO_OUTPUT_FORMAT')) { [Environment]::GetEnvironmentVariable('ADO_OUTPUT_FORMAT') } else { 'json' }
        outputPath = [Environment]::GetEnvironmentVariable('ADO_OUTPUT_PATH')
    }
}

try {
    $configuration = Get-EnvironmentConfiguration
    if ($ConfigurationFile) {
        if (-not (Test-Path -LiteralPath $ConfigurationFile -PathType Leaf)) { throw 'Configuration file does not exist.' }
        $loaded = Get-Content -LiteralPath $ConfigurationFile -Raw | ConvertFrom-Json -AsHashtable
        foreach ($key in $loaded.Keys) { $configuration[$key] = $loaded[$key] }
    }
    foreach ($key in @('Organization','SearchTerm','MatchMode','AuthMode','OutputFormat','OutputPath')) {
        if ($PSBoundParameters.ContainsKey($key)) { $configuration[$key.Substring(0,1).ToLowerInvariant() + $key.Substring(1)] = $PSBoundParameters[$key] }
    }
    if ($PSBoundParameters.ContainsKey('Project')) { $configuration.projects = @($Project) }
    if ($PSBoundParameters.ContainsKey('Repository')) { $configuration.repositories = @($Repository) }
    if ($PSBoundParameters.ContainsKey('YamlPath')) { $configuration.yamlPaths = @($YamlPath) }
    if ($PSBoundParameters.ContainsKey('CaseSensitive')) { $configuration.caseSensitive = [bool]$PSBoundParameters['CaseSensitive'] }
    if ($PSBoundParameters.ContainsKey('IncludeRepositoryYaml')) { $configuration.includeRepositoryYaml = [bool]$PSBoundParameters['IncludeRepositoryYaml'] }

    if ($Operation -eq 'configure') {
        if (-not $OutputPath) { throw 'For configure, set -OutputPath to a new configuration file path.' }
        if (Test-Path -LiteralPath $OutputPath) { throw 'Refusing to overwrite an existing configuration file.' }
        $example = [ordered]@{ organization = 'your-organization'; projects = @(); repositories = @(); yamlPaths = @(); searchTerm = 'VARIABLE_NAME'; matchMode = 'exact'; caseSensitive = $false; includeRepositoryYaml = $false; authMode = 'environment-token'; outputFormat = 'json'; outputPath = $null }
        $parent = Split-Path -Parent $OutputPath
        if ($parent) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
        [IO.File]::WriteAllText([IO.Path]::GetFullPath($OutputPath), ($example | ConvertTo-Json -Depth 8) + "`n", [Text.UTF8Encoding]::new($false))
        Write-Output "Wrote credential-free configuration template: $OutputPath"
        exit 0
    }

    if ($Operation -eq 'validate') {
        $organizationInfo = Test-AdoSearchConfiguration -Configuration $configuration
        Write-Output ([pscustomobject]@{ valid = $true; organization = $organizationInfo.OrganizationName; matchMode = $configuration.matchMode; repositoryYaml = [bool]$configuration.includeRepositoryYaml } | ConvertTo-Json -Compress)
        exit 0
    }

    if ($Operation -eq 'plan') {
        $organizationInfo = Test-AdoSearchConfiguration -Configuration $configuration
        $plan = [ordered]@{ operation = 'read-only-plan'; organization = $organizationInfo.OrganizationName; projectFilters = @($configuration.projects); repositoryFilters = @($configuration.repositories); yamlPathFilters = @($configuration.yamlPaths); resources = @('accessible projects', 'classic and YAML build definitions', 'project variable groups'); repositoryYaml = [bool]$configuration.includeRepositoryYaml; authMode = $configuration.authMode; writesData = $false; caveat = 'Only resources visible to the identity are included; repository YAML requires Code Read and is limited to selected paths or configured pipeline YAML files.' }
        Write-Output ($plan | ConvertTo-Json -Depth 6)
        exit 0
    }

    if ($Operation -eq 'execute') {
        $report = Invoke-AdoVariableSearch -Configuration $configuration
        $writtenPaths = @(Write-AdoSearchReport -Report $report -Format $configuration.outputFormat -OutputPath $configuration.outputPath -JsonReportPath $ReportPath)
        Write-Output ("{0}: {1} projects, {2} pipelines, {3} variable groups, {4} matches, {5} incomplete resources." -f $report.scanStatus, $report.summary.projectsDiscovered, $report.summary.pipelinesDiscovered, $report.summary.variableGroupsDiscovered, $report.summary.matchesFound, $report.summary.incompleteScans)
        foreach ($writtenPath in $writtenPaths) { Write-Output "Report: $writtenPath" }
        if ($report.scanStatus -eq 'FAILED') { exit 1 }
        if ($report.scanStatus -eq 'PARTIALLY_COMPLETED') { exit 2 }
        exit 0
    }

    if ($Operation -eq 'verify') {
        if (-not $ReportPath -or -not (Test-Path -LiteralPath $ReportPath -PathType Leaf)) { throw 'verify requires -ReportPath to an existing JSON scan report.' }
        $report = Get-Content -LiteralPath $ReportPath -Raw | ConvertFrom-Json
        if ($report.schemaVersion -ne '1.0' -or $report.scanStatus -notin @('COMPLETED', 'PARTIALLY_COMPLETED', 'FAILED') -or $null -eq $report.summary.matchesFound) { throw 'Report is invalid or missing required scan evidence.' }
        Write-Output ([pscustomobject]@{ valid = $true; scanStatus = $report.scanStatus; matchCount = $report.summary.matchesFound } | ConvertTo-Json -Compress)
        if ($report.scanStatus -eq 'FAILED') { exit 1 }
        if ($report.scanStatus -eq 'PARTIALLY_COMPLETED') { exit 2 }
        exit 0
    }
} catch {
    $message = $_.Exception.Message
    if ($message -match '(?i)(token|password|secret|credential|private.?key)\s*[:=]') { $message = 'Operation failed; sensitive details were redacted.' }
    [Console]::Error.WriteLine($message)
    exit 3
}
