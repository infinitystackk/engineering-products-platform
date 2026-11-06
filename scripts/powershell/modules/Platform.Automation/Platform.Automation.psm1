Set-StrictMode -Version Latest

function Test-PlatformConfiguration {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [ValidateSet('local', 'dev', 'qa', 'uat', 'staging', 'prod')]
        [string] $EnvironmentName
    )

    $requiredNames = @('PLATFORM_ENVIRONMENT')
    $missing = @(
        foreach ($name in $requiredNames) {
            if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
                $name
            }
        }
    )

    if ($missing.Count -gt 0) {
        throw "Missing required configuration variables: $($missing -join ', ')"
    }

    $configuredEnvironment = [Environment]::GetEnvironmentVariable('PLATFORM_ENVIRONMENT')
    if ($configuredEnvironment -ne $EnvironmentName) {
        throw "PLATFORM_ENVIRONMENT '$configuredEnvironment' does not match requested environment '$EnvironmentName'."
    }

    [pscustomobject]@{
        Environment = $EnvironmentName
        IsValid = $true
        CheckedAtUtc = [DateTimeOffset]::UtcNow
    }
}

Export-ModuleMember -Function Test-PlatformConfiguration
