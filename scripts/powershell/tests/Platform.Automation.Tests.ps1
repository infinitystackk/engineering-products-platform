BeforeAll {
    $modulePath = Join-Path $PSScriptRoot '..' 'modules' 'Platform.Automation' 'Platform.Automation.psm1'
    Import-Module $modulePath -Force
}

Describe 'Test-PlatformConfiguration' {
    BeforeEach {
        $env:PLATFORM_ENVIRONMENT = 'dev'
    }

    It 'accepts a matching environment and returns a valid result' {
        $result = Test-PlatformConfiguration -EnvironmentName dev
        $result.IsValid | Should -BeTrue
        $result.Environment | Should -Be 'dev'
    }

    It 'rejects a mismatch instead of silently deploying to another environment' {
        { Test-PlatformConfiguration -EnvironmentName qa } | Should -Throw
    }

    AfterEach {
        Remove-Item Env:PLATFORM_ENVIRONMENT -ErrorAction SilentlyContinue
    }
}
