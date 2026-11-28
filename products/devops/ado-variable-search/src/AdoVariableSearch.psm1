Set-StrictMode -Version Latest

$script:AdoApiVersion = '7.1'
$script:SensitiveNamePattern = '(?i)(token|password|secret|credential|client.?secret|private.?key)'

function ConvertTo-AdoOrganization {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Organization)

    $value = $Organization.Trim().TrimEnd('/')
    if ($value -match '^https://dev\.azure\.com/([A-Za-z0-9][A-Za-z0-9-]*)(?:/)?$') {
        return [pscustomobject]@{ Name = $Matches[1]; Url = "https://dev.azure.com/$($Matches[1])" }
    }
    if ($value -match '^[A-Za-z0-9][A-Za-z0-9-]*$') {
        return [pscustomobject]@{ Name = $value; Url = "https://dev.azure.com/$value" }
    }
    throw 'Organization must be a name or an https://dev.azure.com/{organization} URL.'
}

function Test-AdoSearchConfiguration {
    [CmdletBinding()]
    param([Parameter(Mandatory)][System.Collections.IDictionary]$Configuration)

    $allowed = @('organization', 'projects', 'repositories', 'yamlPaths', 'searchTerm', 'matchMode', 'caseSensitive', 'includeRepositoryYaml', 'authMode', 'outputFormat', 'outputPath')
    $unknown = @($Configuration.Keys | Where-Object { $_ -notin $allowed })
    if ($unknown.Count -gt 0) { throw "Configuration contains unsupported fields: $($unknown -join ', ')." }
    foreach ($required in @('organization', 'projects', 'searchTerm', 'matchMode', 'caseSensitive', 'includeRepositoryYaml', 'authMode', 'outputFormat')) {
        if (-not $Configuration.Contains($required)) { throw "Configuration is missing required field '$required'." }
    }
    $organization = ConvertTo-AdoOrganization -Organization ([string]$Configuration.organization)
    $term = [string]$Configuration.searchTerm
    if ([string]::IsNullOrWhiteSpace($term) -or $term.Length -gt 256) {
        throw 'searchTerm must contain between 1 and 256 characters.'
    }
    if ($Configuration.matchMode -notin @('exact', 'pattern')) {
        throw 'matchMode must be exact or pattern.'
    }
    if ($Configuration.matchMode -eq 'pattern') {
        try { [void][regex]::new($term, [System.Text.RegularExpressions.RegexOptions]::None, [TimeSpan]::FromMilliseconds(250)) }
        catch { throw 'searchTerm is not a valid bounded regular expression.' }
    }
    if ($Configuration.authMode -notin @('environment-token', 'azure-cli', 'pat')) {
        throw 'authMode must be environment-token, azure-cli, or pat.'
    }
    if ($Configuration.outputFormat -notin @('json', 'csv')) {
        throw 'outputFormat must be json or csv.'
    }
    if ($null -ne $Configuration.projects -and $Configuration.projects -isnot [array]) {
        throw 'projects must be an array of project names.'
    }
    foreach ($filterName in @('repositories', 'yamlPaths')) {
        if ($Configuration.Contains($filterName) -and $null -ne $Configuration[$filterName] -and $Configuration[$filterName] -isnot [array]) { throw "$filterName must be an array of exact names or paths." }
        if ($Configuration.Contains($filterName) -and @($Configuration[$filterName] | Where-Object { [string]::IsNullOrWhiteSpace([string]$_) }).Count -gt 0) { throw "$filterName entries must be non-empty strings." }
    }
    if (@($Configuration.projects | Where-Object { [string]::IsNullOrWhiteSpace([string]$_) }).Count -gt 0) { throw 'projects entries must be non-empty names.' }
    if ($Configuration.caseSensitive -isnot [bool] -or $Configuration.includeRepositoryYaml -isnot [bool]) { throw 'caseSensitive and includeRepositoryYaml must be booleans.' }
    if ($Configuration.Contains('outputPath') -and $null -ne $Configuration['outputPath'] -and ([string]$Configuration['outputPath']).Length -gt 1024) { throw 'outputPath is too long.' }
    return [pscustomobject]@{ OrganizationName = $organization.Name; OrganizationUrl = $organization.Url }
}

function Test-AdoVariableMatch {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][string]$SearchTerm,
        [ValidateSet('exact', 'pattern')][string]$MatchMode = 'exact',
        [switch]$CaseSensitive
    )
    $comparison = if ($CaseSensitive) { [StringComparison]::Ordinal } else { [StringComparison]::OrdinalIgnoreCase }
    if ($MatchMode -eq 'exact') { return [string]::Equals($Name, $SearchTerm, $comparison) }
    $options = [System.Text.RegularExpressions.RegexOptions]::CultureInvariant
    if (-not $CaseSensitive) { $options = $options -bor [System.Text.RegularExpressions.RegexOptions]::IgnoreCase }
    try { return [regex]::IsMatch($Name, $SearchTerm, $options, [TimeSpan]::FromMilliseconds(250)) }
    catch { throw 'The configured search pattern is invalid or exceeded its time limit.' }
}

function Get-AdoAuthenticationHeader {
    [CmdletBinding()]
    param([Parameter(Mandatory)][ValidateSet('environment-token', 'azure-cli', 'pat')][string]$Mode)

    if ($Mode -eq 'pat') {
        $pat = [Environment]::GetEnvironmentVariable('ADO_PAT')
        if ([string]::IsNullOrWhiteSpace($pat)) { throw 'ADO_PAT is not configured.' }
        $encoded = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes(":$pat"))
        $pat = $null
        return [pscustomobject]@{ Header = @{ Authorization = "Basic $encoded" }; IdentityType = 'personal-access-token' }
    }

    $token = [Environment]::GetEnvironmentVariable('ADO_ACCESS_TOKEN')
    $identity = 'Microsoft Entra bearer token from environment'
    if ($Mode -eq 'azure-cli') {
        if (-not [string]::IsNullOrWhiteSpace($token)) {
            $identity = 'Microsoft Entra bearer token from environment'
        } else {
            $az = Get-Command az -ErrorAction SilentlyContinue
            if (-not $az) { throw 'Azure CLI is required for authMode azure-cli.' }
            $token = & $az.Source account get-access-token --resource 499b84ac-1321-427f-aa17-267ca6975798 --query accessToken --output tsv 2>$null
            if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($token)) { throw 'Azure CLI could not obtain an Azure DevOps resource token.' }
            $identity = 'Microsoft Entra token from the current Azure CLI identity'
        }
    }
    if ([string]::IsNullOrWhiteSpace($token)) { throw 'ADO_ACCESS_TOKEN is not configured.' }
    return [pscustomobject]@{ Header = @{ Authorization = "Bearer $token" }; IdentityType = $identity }
}

function Get-AdoSafeError {
    [CmdletBinding()]
    param([Parameter(Mandatory)][System.Management.Automation.ErrorRecord]$ErrorRecord)
    $response = $null
    if ($ErrorRecord.Exception.PSObject.Properties.Name -contains 'Response') { $response = $ErrorRecord.Exception.Response }
    $status = $null
    if ($ErrorRecord.Exception.Data.Contains('StatusCode')) { $status = [int]$ErrorRecord.Exception.Data['StatusCode'] }
    elseif ($null -ne $response -and $null -ne $response.StatusCode) { $status = [int]$response.StatusCode }
    $isTimeout = $false
    $inner = $ErrorRecord.Exception
    while ($null -ne $inner) {
        if ($inner -is [TimeoutException] -or $inner -is [System.OperationCanceledException]) { $isTimeout = $true; break }
        $inner = $inner.InnerException
    }
    $category = if ($ErrorRecord.Exception.Data.Contains('Category')) { [string]$ErrorRecord.Exception.Data['Category'] } elseif ($isTimeout) { 'network-timeout' } else { switch ($status) {
        401 { 'authentication-failed' }
        403 { 'permission-denied' }
        404 { 'resource-not-found' }
        429 { 'throttled' }
        { $_ -ge 500 } { 'service-error' }
        default { 'request-failed' }
    } }
    if ($null -eq $status -and $ErrorRecord.Exception.Data.Contains('StatusCode')) { $status = [int]$ErrorRecord.Exception.Data['StatusCode'] }
    return [pscustomobject]@{ StatusCode = $status; Category = $category; Message = "Azure DevOps request failed ($category). Response details were suppressed to protect pipeline data." }
}

function Invoke-AdoRequest {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][uri]$Uri,
        [Parameter(Mandatory)][hashtable]$Headers,
        [ValidateRange(1, 8)][int]$MaxAttempts = 4,
        [ValidateRange(1, 120)][int]$TimeoutSeconds = 30
    )
    for ($attempt = 1; $attempt -le $MaxAttempts; $attempt++) {
        $responseHeaders = $null
        try {
            $body = Invoke-RestMethod -Method Get -Uri $Uri -Headers $Headers -TimeoutSec $TimeoutSeconds -ResponseHeadersVariable responseHeaders -ErrorAction Stop
            return [pscustomobject]@{ Body = $body; Headers = $responseHeaders }
        } catch {
            $safe = Get-AdoSafeError -ErrorRecord $_
            $retryable = $safe.Category -in @('throttled', 'service-error')
            if (-not $retryable -or $attempt -eq $MaxAttempts) {
                $exception = [InvalidOperationException]::new($safe.Message)
                $exception.Data['StatusCode'] = $safe.StatusCode
                $exception.Data['Category'] = $safe.Category
                throw $exception
            }
            $delay = [Math]::Min(30, [Math]::Pow(2, $attempt))
            $retryAfter = $null
            if ($_.Exception.PSObject.Properties.Name -contains 'Response' -and $_.Exception.Response) {
                $retryAfter = $_.Exception.Response.Headers['Retry-After']
            }
            if ($retryAfter -match '^\d+$') { $delay = [Math]::Min(60, [int]$retryAfter) }
            Start-Sleep -Seconds $delay
        }
    }
}

function Get-AdoPagedValue {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$BaseUri, [Parameter(Mandatory)][hashtable]$Headers,
          [ValidateRange(1, 1000)][int]$PageSize = 100)
    $values = [System.Collections.Generic.List[object]]::new()
    $continuation = $null
    $page = 0
    do {
        $page++
        if ($page -gt 10000) { throw 'Pagination safety limit reached.' }
        $separator = if ($BaseUri.Contains('?')) { '&' } else { '?' }
        $uri = "$BaseUri$separator`$top=$PageSize&api-version=$script:AdoApiVersion"
        if ($continuation) { $uri += '&continuationToken=' + [uri]::EscapeDataString([string]$continuation) }
        $response = Invoke-AdoRequest -Uri $uri -Headers $Headers
        $body = $response.Body
        $valueProperty = if ($null -ne $body) { $body.PSObject.Properties['value'] } else { $null }
        if ($null -eq $valueProperty) { throw 'Azure DevOps returned an invalid paginated response.' }
        $pageValues = @($valueProperty.Value)
        foreach ($item in $pageValues) { $values.Add($item) }
        $continuation = $null
        if ($response.Headers -and $response.Headers['x-ms-continuationtoken']) { $continuation = $response.Headers['x-ms-continuationtoken'] }
        if (-not $continuation) { $continuation = Get-AdoPropertyValue -Object $body -Name 'continuationToken' }
    } while (-not [string]::IsNullOrWhiteSpace([string]$continuation))
    return $values.ToArray()
}

function ConvertTo-AdoVariableMatch {
    param($Configuration, $OrganizationName, $ProjectName, $Pipeline, [string]$VariableName,
          [string]$MatchType, [string]$SourceResource, [string]$InspectionStatus = 'inspected',
          [string]$Repository = '', [string]$YamlPath = '', [bool]$IsSecret = $false)
    if (-not (Test-AdoVariableMatch -Name $VariableName -SearchTerm $Configuration.searchTerm -MatchMode $Configuration.matchMode -CaseSensitive:$Configuration.caseSensitive)) { return $null }
    [pscustomobject][ordered]@{
        organization = $OrganizationName
        project = $ProjectName
        pipelineName = $Pipeline.name
        pipelineId = $Pipeline.id
        pipelineType = $Pipeline.type
        pipelineQueueStatus = if ($Pipeline.queueStatus) { $Pipeline.queueStatus } else { 'unknown' }
        repository = $Repository
        yamlPath = $YamlPath
        variableName = $VariableName
        matchType = $MatchType
        sourceResource = $SourceResource
        inspectionStatus = $InspectionStatus
        visibility = if ($IsSecret) { 'secret-metadata-only' } else { 'name-visible-value-omitted' }
        limitation = if ($IsSecret) { 'Secret value was not read, searched, or exported.' } else { $null }
    }
}

function Get-AdoVariableName {
    param($Object)
    $names = [System.Collections.Generic.List[object]]::new()
    if ($null -eq $Object) { return $names.ToArray() }
    foreach ($property in $Object.PSObject.Properties) {
        $item = $property.Value
        $secret = $false
        if ($null -ne $item -and $item.PSObject.Properties.Name -contains 'isSecret') { $secret = [bool]$item.isSecret }
        $names.Add([pscustomobject]@{ Name = [string]$property.Name; IsSecret = $secret })
    }
    return $names.ToArray()
}

function Get-AdoPropertyValue {
    param($Object, [Parameter(Mandatory)][string]$Name)
    if ($null -eq $Object) { return $null }
    $property = $Object.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}

function Get-AdoYamlVariable {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Text)
    $found = [System.Collections.Generic.List[object]]::new()
    $lines = $Text -split "`r?`n"
    $inVariables = $false
    $variablesIndent = -1
    foreach ($line in $lines) {
        if ($line -match '^\s*#') { continue }
        if ($line -match '^(\s*)variables\s*:\s*(?:#.*)?$') {
            $inVariables = $true; $variablesIndent = $Matches[1].Length; continue
        }
        if ($inVariables -and $line -match '^\s*\S' -and $line -notmatch '^\s*#') {
            $indent = $line.Length - $line.TrimStart().Length
            if ($indent -le $variablesIndent) { $inVariables = $false }
        }
        if ($inVariables) {
            if ($line -match '^\s*-\s*name\s*:\s*["'']?([A-Za-z_][A-Za-z0-9_.-]*)') { $found.Add($Matches[1]) }
            elseif ($line -match '^\s+([A-Za-z_][A-Za-z0-9_.-]*)\s*:\s*') { $found.Add($Matches[1]) }
        }
        foreach ($pattern in @('\$\(([A-Za-z_][A-Za-z0-9_.-]*)\)', '\$\{\{\s*variables\.([A-Za-z_][A-Za-z0-9_.-]*)\s*\}\}', '\$\{\{\s*variables\[[''""]([^''""]+)[''""]\]\s*\}\}', '\$\[\s*variables\.([A-Za-z_][A-Za-z0-9_.-]*)\s*\]', '\bvariables\.([A-Za-z_][A-Za-z0-9_.-]*)\b', '\bvariables\[[''""]([^''""]+)[''""]\]')) {
            foreach ($match in [regex]::Matches($line, $pattern)) {
                $candidate = $match.Groups | Where-Object { $_.Success -and $_.Name -match '^\d+$' -and $_.Index -gt $match.Groups[0].Index } | Select-Object -First 1
                if ($candidate) { $found.Add($candidate.Value) }
            }
        }
    }
    return @($found | Sort-Object -Unique)
}

function Get-AdoYamlVariableDefinition {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Text)
    $definitions = [System.Collections.Generic.List[string]]::new()
    $inVariables = $false
    $variablesIndent = -1
    foreach ($line in ($Text -split "`r?`n")) {
        if ($line -match '^\s*#') { continue }
        if ($line -match '^(\s*)variables\s*:\s*(?:#.*)?$') { $inVariables = $true; $variablesIndent = $Matches[1].Length; continue }
        if ($inVariables -and $line -match '^\s*\S' -and ($line.Length - $line.TrimStart().Length) -le $variablesIndent) { $inVariables = $false }
        if (-not $inVariables) { continue }
        if ($line -match '^\s*-\s*name\s*:\s*["'']?([A-Za-z_][A-Za-z0-9_.-]*)') { $definitions.Add($Matches[1]) }
        elseif ($line -match '^\s+([A-Za-z_][A-Za-z0-9_.-]*)\s*:\s*') { $definitions.Add($Matches[1]) }
    }
    return @($definitions | Sort-Object -Unique)
}

function Get-AdoYamlGroupReference {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Text)
    $groups = [System.Collections.Generic.List[string]]::new()
    foreach ($line in ($Text -split "`r?`n")) {
        if ($line -match '^\s*-\s*group\s*:\s*["'']?([A-Za-z0-9_. -]+?)["'']?\s*(?:#.*)?$') { $groups.Add($Matches[1].Trim()) }
    }
    return @($groups | Sort-Object -Unique)
}

function Get-AdoYamlText {
    param([string]$OrganizationUrl, [string]$ProjectId, [string]$RepositoryId,
          [string]$Path, [string]$Branch, [hashtable]$Headers)
    $query = [ordered]@{ path = $Path; includeContent = 'true'; 'versionDescriptor.version' = $Branch; 'versionDescriptor.versionType' = 'branch'; 'api-version' = $script:AdoApiVersion }
    $queryString = ($query.GetEnumerator() | ForEach-Object { [uri]::EscapeDataString($_.Key) + '=' + [uri]::EscapeDataString([string]$_.Value) }) -join '&'
    $url = "$OrganizationUrl/$([uri]::EscapeDataString($ProjectId))/_apis/git/repositories/$([uri]::EscapeDataString($RepositoryId))/items?$queryString"
    $response = Invoke-AdoRequest -Uri $url -Headers $Headers
    $content = Get-AdoPropertyValue -Object $response.Body -Name 'content'
    if ($null -ne $content) { return [string]$content }
    throw 'Repository API returned no YAML content.'
}

function Write-AdoSearchReport {
    [CmdletBinding()]
    param([Parameter(Mandatory)]$Report, [Parameter(Mandatory)][ValidateSet('json', 'csv')][string]$Format,
          [string]$OutputPath, [string]$JsonReportPath)
    $targets = @($OutputPath, $JsonReportPath) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    $fullTargets = @($targets | ForEach-Object { [IO.Path]::GetFullPath($_) })
    if (@($fullTargets | Sort-Object -Unique).Count -ne $fullTargets.Count) { throw 'Report output paths must be different.' }
    foreach ($target in $fullTargets) { if (Test-Path -LiteralPath $target) { throw 'Refusing to overwrite an existing report.' } }
    $writes = [System.Collections.Generic.List[object]]::new()
    if ($OutputPath) {
        $full = [IO.Path]::GetFullPath($OutputPath)
        $parent = [IO.Path]::GetDirectoryName($full)
        if ($parent) { [IO.Directory]::CreateDirectory($parent) | Out-Null }
        if ($Format -eq 'json') { $content = ($Report | ConvertTo-Json -Depth 20) + "`n" }
        else {
            $headers = @('organization','project','pipelineName','pipelineId','pipelineType','pipelineQueueStatus','repository','yamlPath','variableName','matchType','sourceResource','inspectionStatus','visibility','limitation')
            if (@($Report.matches).Count -gt 0) { $content = (@($Report.matches | ConvertTo-Csv -NoTypeInformation) -join "`n") + "`n" }
            else { $content = ($headers -join ',') + "`n" }
        }
        $stream = [IO.File]::Open($full, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        $writer = $null
        try { $writer = [IO.StreamWriter]::new($stream, [Text.UTF8Encoding]::new($false)); $writer.Write($content); $writer.Flush() }
        finally { if ($writer) { $writer.Dispose() } else { $stream.Dispose() } }
        $writes.Add($full)
    }
    if ($JsonReportPath) {
        $full = [IO.Path]::GetFullPath($JsonReportPath)
        $parent = [IO.Path]::GetDirectoryName($full)
        if ($parent) { [IO.Directory]::CreateDirectory($parent) | Out-Null }
        $stream = [IO.File]::Open($full, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        $writer = $null
        try { $writer = [IO.StreamWriter]::new($stream, [Text.UTF8Encoding]::new($false)); $writer.Write(($Report | ConvertTo-Json -Depth 20) + "`n"); $writer.Flush() }
        finally { if ($writer) { $writer.Dispose() } else { $stream.Dispose() } }
        $writes.Add($full)
    }
    return $writes.ToArray()
}

function Invoke-AdoVariableSearch {
    [CmdletBinding()]
    param([Parameter(Mandatory)][System.Collections.IDictionary]$Configuration)
    $validated = Test-AdoSearchConfiguration -Configuration $Configuration
    $repositoryFilters = @()
    if ($Configuration.Contains('repositories') -and $null -ne $Configuration['repositories']) { $repositoryFilters = @($Configuration['repositories']) }
    $yamlPathFilters = @()
    if ($Configuration.Contains('yamlPaths') -and $null -ne $Configuration['yamlPaths']) { $yamlPathFilters = @($Configuration['yamlPaths']) }
    $auth = Get-AdoAuthenticationHeader -Mode $Configuration.authMode
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $matchRecords = [System.Collections.Generic.List[object]]::new()
    $errors = [System.Collections.Generic.List[object]]::new()
    $counts = [ordered]@{ projectsDiscovered = 0; pipelinesDiscovered = 0; variableGroupsDiscovered = 0; resourcesInspected = 0; resourcesSkipped = 0; resourcesFiltered = 0; permissionFailures = 0; apiErrors = 0; incompleteScans = 0 }
    $projectUri = "$($validated.OrganizationUrl)/_apis/projects"
    $projectDiscoveryFailed = $false
    try { $projects = @(Get-AdoPagedValue -BaseUri $projectUri -Headers $auth.Header) }
    catch { $safe = Get-AdoSafeError -ErrorRecord $_; $errors.Add([pscustomobject]@{ resource = 'projects'; inspectionStatus = 'inaccessible'; category = $safe.Category; statusCode = $safe.StatusCode; message = $safe.Message }); $counts.apiErrors++; if ($safe.Category -eq 'permission-denied') { $counts.permissionFailures++ }; $counts.incompleteScans++; $projectDiscoveryFailed = $true; $projects = @() }
    if ($Configuration.projects.Count -gt 0 -and -not $projectDiscoveryFailed) {
        $missingFilters = @($Configuration.projects | Where-Object { $_ -notin @($projects | ForEach-Object { $_.name }) })
        if ($missingFilters.Count -gt 0) { $errors.Add([pscustomobject]@{ resource = 'project-filter'; inspectionStatus = 'inaccessible-or-not-found'; category = 'project-not-visible-or-not-found'; message = "One or more selected projects were not present in accessible project discovery: $($missingFilters -join ', ')." }); $counts.resourcesSkipped += $missingFilters.Count; $counts.incompleteScans++ }
        $projects = @($projects | Where-Object { $Configuration.projects -contains $_.name })
    }
    $counts.projectsDiscovered = $projects.Count
    foreach ($project in $projects) {
        $projectId = [string](Get-AdoPropertyValue -Object $project -Name 'id')
        $projectName = [string](Get-AdoPropertyValue -Object $project -Name 'name')
        $escapedProject = [uri]::EscapeDataString($projectId)
        $definitionsUri = "$($validated.OrganizationUrl)/$escapedProject/_apis/build/definitions?includeAllProperties=true"
        $groupsUri = "$($validated.OrganizationUrl)/$escapedProject/_apis/distributedtask/variablegroups"
        $definitions = @()
        try { $definitions = @(Get-AdoPagedValue -BaseUri $definitionsUri -Headers $auth.Header) }
        catch { $safe = Get-AdoSafeError -ErrorRecord $_; $errors.Add([pscustomobject]@{ resource = "pipelines:$projectName"; inspectionStatus = 'inaccessible'; category = $safe.Category; statusCode = $safe.StatusCode; message = $safe.Message }); $counts.apiErrors++; $counts.resourcesSkipped++; if ($safe.Category -eq 'permission-denied') { $counts.permissionFailures++ }; $counts.incompleteScans++ }
        $groups = @()
        try { $groups = @(Get-AdoPagedValue -BaseUri $groupsUri -Headers $auth.Header) }
        catch { $safe = Get-AdoSafeError -ErrorRecord $_; $errors.Add([pscustomobject]@{ resource = "variable-groups:$projectName"; inspectionStatus = 'inaccessible'; category = $safe.Category; statusCode = $safe.StatusCode; message = $safe.Message }); $counts.apiErrors++; $counts.resourcesSkipped++; if ($safe.Category -eq 'permission-denied') { $counts.permissionFailures++ }; $counts.incompleteScans++ }
        $counts.pipelinesDiscovered += $definitions.Count
        $counts.variableGroupsDiscovered += $groups.Count
        foreach ($group in $groups) {
            $groupPipeline = [pscustomobject]@{ id = $null; name = $null; type = 'variable-group'; queueStatus = 'n/a' }
            $counts.resourcesInspected++
            foreach ($variable in (Get-AdoVariableName -Object (Get-AdoPropertyValue -Object $group -Name 'variables'))) {
                $match = ConvertTo-AdoVariableMatch -Configuration $Configuration -OrganizationName $validated.OrganizationName -ProjectName $projectName -Pipeline $groupPipeline -VariableName $variable.Name -MatchType 'variable-group-definition' -SourceResource "variable-group:$($group.id):$($group.name)" -IsSecret $variable.IsSecret
                if ($match) { $matchRecords.Add($match) }
            }
        }
        foreach ($definition in $definitions) {
            $process = Get-AdoPropertyValue -Object $definition -Name 'process'
            $yamlFilename = [string](Get-AdoPropertyValue -Object $process -Name 'yamlFilename')
            $processType = Get-AdoPropertyValue -Object $process -Name 'type'
            $type = if ($yamlFilename -or $processType -eq 2) { 'yaml' } else { 'classic' }
            $queueStatus = Get-AdoPropertyValue -Object $definition -Name 'queueStatus'
            $pipeline = [pscustomobject]@{ id = $definition.id; name = $definition.name; type = $type; queueStatus = $queueStatus }
            $counts.resourcesInspected++
            foreach ($variable in (Get-AdoVariableName -Object (Get-AdoPropertyValue -Object $definition -Name 'variables'))) {
                $match = ConvertTo-AdoVariableMatch -Configuration $Configuration -OrganizationName $validated.OrganizationName -ProjectName $projectName -Pipeline $pipeline -VariableName $variable.Name -MatchType 'pipeline-variable-definition' -SourceResource 'build-definition' -IsSecret $variable.IsSecret
                if ($match) { $matchRecords.Add($match) }
            }
            $definitionGroups = Get-AdoPropertyValue -Object $definition -Name 'variableGroups'
            $associatedGroupIds = @($definitionGroups | ForEach-Object { [string](Get-AdoPropertyValue -Object $_ -Name 'id') })
            foreach ($group in $groups | Where-Object { $associatedGroupIds -contains [string]$_.id }) {
                foreach ($variable in (Get-AdoVariableName -Object (Get-AdoPropertyValue -Object $group -Name 'variables'))) {
                    $match = ConvertTo-AdoVariableMatch -Configuration $Configuration -OrganizationName $validated.OrganizationName -ProjectName $projectName -Pipeline $pipeline -VariableName $variable.Name -MatchType 'associated-variable-group-reference' -SourceResource "variable-group:$($group.id):$($group.name)" -IsSecret $variable.IsSecret
                    if ($match) { $matchRecords.Add($match) }
                }
            }
            if ($Configuration.includeRepositoryYaml -and $type -eq 'yaml') {
                $repository = Get-AdoPropertyValue -Object $definition -Name 'repository'
                $path = $yamlFilename
                $repositoryId = [string](Get-AdoPropertyValue -Object $repository -Name 'id')
                $repositoryName = [string](Get-AdoPropertyValue -Object $repository -Name 'name')
                $repositoryFilterMatches = $repositoryFilters.Count -eq 0 -or @($repositoryFilters | Where-Object { [string]::Equals([string]$_, $repositoryName, [StringComparison]::OrdinalIgnoreCase) -or [string]::Equals([string]$_, $repositoryId, [StringComparison]::OrdinalIgnoreCase) }).Count -gt 0
                $normalizedPath = $path.Replace('\', '/')
                $yamlPathFilterMatches = $yamlPathFilters.Count -eq 0 -or @($yamlPathFilters | Where-Object { [string]::Equals(([string]$_).Replace('\', '/'), $normalizedPath, [StringComparison]::OrdinalIgnoreCase) }).Count -gt 0
                if (-not $repositoryFilterMatches -or -not $yamlPathFilterMatches) { $counts.resourcesFiltered++; continue }
                if ($repositoryId -and $path) {
                    try {
                        $branch = [string](Get-AdoPropertyValue -Object $repository -Name 'defaultBranch')
                        if ($branch.StartsWith('refs/heads/')) { $branch = $branch.Substring(11) }
                        if ([string]::IsNullOrWhiteSpace($branch)) { throw 'Repository default branch is not available.' }
                        $yaml = Get-AdoYamlText -OrganizationUrl $validated.OrganizationUrl -ProjectId $projectId -RepositoryId $repositoryId -Path $path -Branch $branch -Headers $auth.Header
                        $definitionsInYaml = @(Get-AdoYamlVariableDefinition -Text $yaml)
                        $yamlGroupNames = @(Get-AdoYamlGroupReference -Text $yaml)
                        $associatedYamlGroups = @($groups | Where-Object { $yamlGroupNames -contains [string](Get-AdoPropertyValue -Object $_ -Name 'name') })
                        foreach ($variableName in (Get-AdoYamlVariable -Text $yaml)) {
                            $matchType = if ($definitionsInYaml -contains $variableName) { 'yaml-variable-definition' } else { 'yaml-variable-reference' }
                            $match = ConvertTo-AdoVariableMatch -Configuration $Configuration -OrganizationName $validated.OrganizationName -ProjectName $projectName -Pipeline $pipeline -VariableName $variableName -MatchType $matchType -SourceResource 'repository-yaml' -Repository ([string](Get-AdoPropertyValue -Object $repository -Name 'name')) -YamlPath $path
                            if ($match) { $matchRecords.Add($match) }
                            foreach ($group in $associatedYamlGroups) {
                                $groupVariables = @(Get-AdoVariableName -Object (Get-AdoPropertyValue -Object $group -Name 'variables') | Where-Object { $_.Name -ceq $variableName } | Select-Object -First 1)
                                if ($groupVariables.Count -gt 0) {
                                    $groupId = Get-AdoPropertyValue -Object $group -Name 'id'
                                    $groupName = Get-AdoPropertyValue -Object $group -Name 'name'
                                    $groupMatch = ConvertTo-AdoVariableMatch -Configuration $Configuration -OrganizationName $validated.OrganizationName -ProjectName $projectName -Pipeline $pipeline -VariableName $variableName -MatchType 'yaml-variable-group-reference' -SourceResource "variable-group:$groupId`:$groupName" -Repository ([string](Get-AdoPropertyValue -Object $repository -Name 'name')) -YamlPath $path -IsSecret $groupVariables[0].IsSecret
                                    if ($groupMatch) { $matchRecords.Add($groupMatch) }
                                }
                            }
                        }
                    } catch {
                        $safe = Get-AdoSafeError -ErrorRecord $_
                        $errors.Add([pscustomobject]@{ resource = "yaml:$projectName/$($definition.name)"; inspectionStatus = 'inaccessible'; category = $safe.Category; statusCode = $safe.StatusCode; message = $safe.Message })
                        $counts.apiErrors++; $counts.resourcesSkipped++; $counts.incompleteScans++
                        if ($safe.Category -eq 'permission-denied') { $counts.permissionFailures++ }
                    }
                } else {
                    $errors.Add([pscustomobject]@{ resource = "yaml:$projectName/$($definition.name)"; inspectionStatus = 'uninspected'; category = 'repository-yaml-path-unavailable'; message = 'The pipeline definition did not expose a repository ID and configured YAML path for inspection.' })
                    $counts.resourcesSkipped++; $counts.incompleteScans++
                }
            }
        }
    }
    $unique = @($matchRecords | Sort-Object organization, project, pipelineId, sourceResource, yamlPath, variableName, matchType -Unique)
    $timer.Stop()
    $status = if ($projectDiscoveryFailed) { 'FAILED' } elseif ($counts.incompleteScans -gt 0 -or $counts.apiErrors -gt 0) { 'PARTIALLY_COMPLETED' } else { 'COMPLETED' }
    return [pscustomobject][ordered]@{
        schemaVersion = '1.0'
        solution = 'ado-variable-search'
        solutionVersion = '1.0.7'
        generatedAtUtc = [DateTime]::UtcNow.ToString('o')
        scanStatus = $status
        executionIdentityType = $auth.IdentityType
        search = [pscustomobject]@{ organization = $validated.OrganizationName; projects = @($Configuration.projects); repositories = $repositoryFilters; yamlPaths = $yamlPathFilters; searchTerm = $Configuration.searchTerm; matchMode = $Configuration.matchMode; caseSensitive = [bool]$Configuration.caseSensitive; includeRepositoryYaml = [bool]$Configuration.includeRepositoryYaml }
        summary = [pscustomobject]@{ projectsDiscovered = $counts.projectsDiscovered; pipelinesDiscovered = $counts.pipelinesDiscovered; variableGroupsDiscovered = $counts.variableGroupsDiscovered; resourcesInspected = $counts.resourcesInspected; resourcesSkipped = $counts.resourcesSkipped; resourcesFiltered = $counts.resourcesFiltered; permissionFailures = $counts.permissionFailures; apiErrors = $counts.apiErrors; incompleteScans = $counts.incompleteScans; matchesFound = $unique.Count; durationMilliseconds = $timer.ElapsedMilliseconds }
        matches = $unique
        errors = $errors.ToArray()
        limitations = @('Only resources visible to the authenticated identity can be discovered.', 'Secret values are never read or searched; variable names and secret metadata may be reported when exposed by Azure DevOps.', 'Repository YAML search inspects each discovered YAML pipeline file only; it does not recursively enumerate every repository file or resolve all template/include semantics.', 'Pipeline run-time expressions, variable values, secure files, key vault contents, release classic pipelines, and inaccessible resources are outside the default search scope.')
    }
}

Export-ModuleMember -Function ConvertTo-AdoOrganization, Test-AdoSearchConfiguration, Test-AdoVariableMatch, Get-AdoAuthenticationHeader, Get-AdoSafeError, Invoke-AdoRequest, Get-AdoPagedValue, Get-AdoYamlVariable, Get-AdoYamlVariableDefinition, Get-AdoYamlGroupReference, Write-AdoSearchReport, Invoke-AdoVariableSearch
