[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('local', 'dev', 'qa', 'uat', 'staging', 'prod')]
    [string] $EnvironmentName
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$modulePath = Join-Path -Path $PSScriptRoot -ChildPath '../modules/Platform.Automation/Platform.Automation.psm1'
Import-Module $modulePath -Force

try {
    $env:PLATFORM_ENVIRONMENT = if ($env:PLATFORM_ENVIRONMENT) { $env:PLATFORM_ENVIRONMENT } else { $EnvironmentName }
    $result = Test-PlatformConfiguration -EnvironmentName $EnvironmentName
    $result | ConvertTo-Json -Depth 4
}
catch {
    Write-Error -Message $_.Exception.Message
    exit 1
}
