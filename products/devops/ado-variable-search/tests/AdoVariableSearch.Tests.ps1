$module = Join-Path $PSScriptRoot '../src/AdoVariableSearch.psm1'
Import-Module $module -Force

Describe 'Configuration and input safety' {
    It 'accepts an organization name and canonical URL' {
        (ConvertTo-AdoOrganization 'contoso').Name | Should -Be 'contoso'
        (ConvertTo-AdoOrganization 'https://dev.azure.com/contoso/').Url | Should -Be 'https://dev.azure.com/contoso'
    }
    It 'rejects non-HTTPS and foreign organization URLs' {
        { ConvertTo-AdoOrganization 'http://dev.azure.com/contoso' } | Should -Throw
        { ConvertTo-AdoOrganization 'https://evil.example/contoso' } | Should -Throw
    }
    It 'rejects an invalid regular expression and unsupported mode' {
        $bad = [ordered]@{ organization='contoso'; projects=@(); searchTerm='['; matchMode='pattern'; caseSensitive=$false; includeRepositoryYaml=$false; authMode='environment-token'; outputFormat='json' }
        { Test-AdoSearchConfiguration $bad } | Should -Throw '*bounded regular expression*'
        $bad.searchTerm='NAME'; $bad.matchMode='fuzzy'
        { Test-AdoSearchConfiguration $bad } | Should -Throw '*matchMode*'
    }
    It 'rejects unknown configuration keys instead of silently ignoring them' {
        $bad=[ordered]@{organization='contoso';projects=@();searchTerm='NAME';matchMode='exact';caseSensitive=$false;includeRepositoryYaml=$false;authMode='environment-token';outputFormat='json';secretValue='do-not-ignore'}
        { Test-AdoSearchConfiguration $bad } | Should -Throw '*unsupported fields*'
    }
}

Describe 'Variable matching and YAML references' {
    It 'supports exact case insensitive and case sensitive matching' {
        Test-AdoVariableMatch -Name 'DbPassword' -SearchTerm 'dbpassword' | Should -BeTrue
        Test-AdoVariableMatch -Name 'DbPassword' -SearchTerm 'dbpassword' -CaseSensitive | Should -BeFalse
    }
    It 'uses bounded regex for pattern matches' {
        Test-AdoVariableMatch -Name 'prod_api_key' -SearchTerm '^(prod|stage)_.*_key$' -MatchMode pattern | Should -BeTrue
        Test-AdoVariableMatch -Name 'dev_api_key' -SearchTerm '^prod_' -MatchMode pattern | Should -BeFalse
    }
    It 'finds YAML variable definitions and references but returns names only' {
        $yaml = @'
variables:
  - name: API_TOKEN
    value: never-export-this
  BUILD_REGION: west
steps:
  - script: echo $(API_TOKEN) ${{ variables.BUILD_REGION }} $[ variables.DEPLOY_SLOT ]
'@
        $names = @(Get-AdoYamlVariable $yaml)
        $names | Should -Contain 'API_TOKEN'
        $names | Should -Contain 'BUILD_REGION'
        $names | Should -Contain 'DEPLOY_SLOT'
        (Get-AdoYamlVariableDefinition $yaml) | Should -Contain 'API_TOKEN'
        (Get-AdoYamlVariableDefinition $yaml) | Should -Contain 'BUILD_REGION'
        ($names -join ',') | Should -Not -Match 'never-export-this'
    }
    It 'identifies YAML variable-group association names' {
        (Get-AdoYamlGroupReference "variables:`n  - group: Shared-Credentials") | Should -Contain 'Shared-Credentials'
    }

    It 'validates optional repository and YAML path filters as arrays' {
        $config=[ordered]@{organization='contoso';projects=@();repositories=@('infra');yamlPaths=@('/azure-pipelines.yml');searchTerm='NAME';matchMode='exact';caseSensitive=$false;includeRepositoryYaml=$true;authMode='environment-token';outputFormat='json'}
        (Test-AdoSearchConfiguration $config).OrganizationName | Should -Be 'contoso'
        $config.yamlPaths='/azure-pipelines.yml'
        { Test-AdoSearchConfiguration $config } | Should -Throw '*yamlPaths must be an array*'
    }
}

Describe 'Authentication and redaction' {
    It 'does not emit the environment token as output' {
        $env:ADO_ACCESS_TOKEN = ('test-' + 'secret-' + 'value')
        try {
            $auth = Get-AdoAuthenticationHeader -Mode environment-token
            $auth.IdentityType | Should -Not -Match 'test-secret-value'
            $auth.Header.Authorization | Should -Be 'Bearer test-secret-value'
        } finally { Remove-Item Env:ADO_ACCESS_TOKEN -ErrorAction SilentlyContinue }
    }
    It 'classifies forbidden responses without exposing response bodies' {
        $exception = [System.Exception]::new('top secret response')
        $exception.Data['StatusCode'] = 403
        $exception.Data['Category'] = 'permission-denied'
        $errorRecord = [System.Management.Automation.ErrorRecord]::new($exception, '403', [System.Management.Automation.ErrorCategory]::PermissionDenied, $null)
        $safe = Get-AdoSafeError $errorRecord
        $safe.Category | Should -Be 'permission-denied'
        $safe.Message | Should -Not -Match 'top secret'
    }
    It 'maps throttling, missing resources, server errors, and timeouts to safe categories' {
        foreach ($case in @(@{code=429; category='throttled'}, @{code=404; category='resource-not-found'}, @{code=503; category='service-error'})) {
            $exception=[System.Exception]::new('sensitive response body'); $exception.Data['StatusCode']=$case.code
            $errorRecord=[System.Management.Automation.ErrorRecord]::new($exception, 'api', [System.Management.Automation.ErrorCategory]::NotSpecified, $null)
            (Get-AdoSafeError $errorRecord).Category | Should -Be $case.category
            (Get-AdoSafeError $errorRecord).Message | Should -Not -Match 'sensitive response body'
        }
        $timeout=[System.Management.Automation.ErrorRecord]::new([TimeoutException]::new('network timed out'), 'timeout', [System.Management.Automation.ErrorCategory]::OperationTimeout, $null)
        (Get-AdoSafeError $timeout).Category | Should -Be 'network-timeout'
        $unauthorized=[System.Exception]::new('sensitive body'); $unauthorized.Data['StatusCode']=401
        $unauthorizedRecord=[System.Management.Automation.ErrorRecord]::new($unauthorized, '401', [System.Management.Automation.ErrorCategory]::SecurityError, $null)
        (Get-AdoSafeError $unauthorizedRecord).Category | Should -Be 'authentication-failed'
    }
    It 'retries HTTP throttling a bounded number of times without logging response text' {
        InModuleScope AdoVariableSearch {
            $script:requestAttempts = 0
            Mock Start-Sleep {}
            Mock Invoke-RestMethod {
                $script:requestAttempts++
                if ($script:requestAttempts -eq 1) {
                    $exception=[System.Exception]::new('sensitive throttling body')
                    $exception.Data['StatusCode']=429
                    $exception.Data['Category']='throttled'
                    throw $exception
                }
                return [pscustomobject]@{ value=@() }
            }
            $response=Invoke-AdoRequest -Uri 'https://dev.azure.com/contoso/_apis/projects?api-version=7.1' -Headers @{} -MaxAttempts 2
            $script:requestAttempts | Should -Be 2
            $response.Body.value.Count | Should -Be 0
            ($response | ConvertTo-Json -Compress) | Should -Not -Match 'sensitive throttling body'
        }
    }
}

Describe 'Azure DevOps fixture discovery' {
    InModuleScope AdoVariableSearch {
        BeforeEach { $env:ADO_ACCESS_TOKEN = ('fixture-' + 'token') }
        AfterEach { Remove-Item Env:ADO_ACCESS_TOKEN -ErrorAction SilentlyContinue }

        It 'follows continuation tokens and reports project, pipeline, group and secret-name matches' {
            Mock Invoke-AdoRequest {
                if ($Uri.ToString() -match '/_apis/projects\?') {
                    if ($Uri.ToString() -match 'continuationToken=next') { return [pscustomobject]@{ Body=[pscustomobject]@{ value=@([pscustomobject]@{id='p2';name='Project Two'}) }; Headers=@{} } }
                    return [pscustomobject]@{ Body=[pscustomobject]@{ value=@([pscustomobject]@{id='p1';name='Project One'}) }; Headers=@{'x-ms-continuationtoken'='next'} }
                }
                if ($Uri.ToString() -match '/p1/_apis/build/definitions') {
                    if ($Uri.ToString() -match 'continuationToken=definitions-next') { return [pscustomobject]@{Body=[pscustomobject]@{value=@([pscustomobject]@{id=8;name='YAML CI';process=[pscustomobject]@{type=2;yamlFilename='/azure-pipelines.yml'};variables=[pscustomobject]@{};variableGroups=@()})};Headers=@{}} }
                    return [pscustomobject]@{ Body=[pscustomobject]@{ value=@([pscustomobject]@{id=7;name='CI';process=[pscustomobject]@{type=1};variables=[pscustomobject]@{DB_PASSWORD=[pscustomobject]@{value='never-leak';isSecret=$true}};variableGroups=@([pscustomobject]@{id=9})}) }; Headers=@{'x-ms-continuationtoken'='definitions-next'} }
                }
                if ($Uri.ToString() -match '/p1/_apis/distributedtask/variablegroups') {
                    if ($Uri.ToString() -match 'continuationToken=groups-next') { return [pscustomobject]@{Body=[pscustomobject]@{value=@()};Headers=@{}} }
                    return [pscustomobject]@{ Body=[pscustomobject]@{ value=@([pscustomobject]@{id=9;name='Shared';variables=[pscustomobject]@{DB_PASSWORD=[pscustomobject]@{value='group-secret';isSecret=$true}}}) }; Headers=@{'x-ms-continuationtoken'='groups-next'} }
                }
                if ($Uri.ToString() -match '/p2/_apis/build/definitions') { return [pscustomobject]@{ Body=[pscustomobject]@{value=@()}; Headers=@{} } }
                if ($Uri.ToString() -match '/p2/_apis/distributedtask/variablegroups') { return [pscustomobject]@{ Body=[pscustomobject]@{value=@()}; Headers=@{} } }
                throw 'Unexpected fixture URL'
            }
            $config=[ordered]@{organization='contoso';projects=@();searchTerm='DB_PASSWORD';matchMode='exact';caseSensitive=$false;includeRepositoryYaml=$false;authMode='environment-token';outputFormat='json'}
            $report=Invoke-AdoVariableSearch $config
            $report.scanStatus | Should -Be 'COMPLETED' -Because ($report.errors | ConvertTo-Json -Compress)
            $report.summary.projectsDiscovered | Should -Be 2
            $report.summary.pipelinesDiscovered | Should -Be 2
            $report.summary.variableGroupsDiscovered | Should -Be 1
            $report.matches.Count | Should -Be 3
            $report.matches.matchType | Should -Contain 'associated-variable-group-reference'
            $json=$report | ConvertTo-Json -Depth 20 -Compress
            $json | Should -Not -Match 'never-leak|group-secret|fixture-token'
            $report.matches[0].visibility | Should -Be 'secret-metadata-only'
        }

        It 'classifies permission failures as partial instead of silently complete' {
            Mock Invoke-AdoRequest {
                if ($Uri.ToString() -match '/_apis/projects\?') { return [pscustomobject]@{Body=[pscustomobject]@{value=@([pscustomobject]@{id='p1';name='Project One'})};Headers=@{}} }
                $exception=[InvalidOperationException]::new('denied'); $exception.Data['Category']='permission-denied'; $exception.Data['StatusCode']=403; throw $exception
            }
            $config=[ordered]@{organization='contoso';projects=@();searchTerm='NAME';matchMode='exact';caseSensitive=$false;includeRepositoryYaml=$false;authMode='environment-token';outputFormat='json'}
            $report=Invoke-AdoVariableSearch $config
            $report.scanStatus | Should -Be 'PARTIALLY_COMPLETED'
            $report.summary.permissionFailures | Should -Be 2
            $report.errors.inspectionStatus | Should -Contain 'inaccessible'
        }

        It 'deduplicates matching records returned from duplicate pipeline entries' {
            Mock Invoke-AdoRequest {
                if ($Uri.ToString() -match '/_apis/projects\?') { return [pscustomobject]@{Body=[pscustomobject]@{value=@([pscustomobject]@{id='p1';name='Project One'})};Headers=@{}} }
                if ($Uri.ToString() -match '/_apis/build/definitions') {
                    $definition=[pscustomobject]@{id=7;name='CI';process=[pscustomobject]@{type=1};variables=[pscustomobject]@{BUILD_REGION=[pscustomobject]@{value='west';isSecret=$false}};variableGroups=@()}
                    return [pscustomobject]@{Body=[pscustomobject]@{value=@($definition,$definition)};Headers=@{}}
                }
                if ($Uri.ToString() -match '/_apis/distributedtask/variablegroups') { return [pscustomobject]@{Body=[pscustomobject]@{value=@()};Headers=@{}} }
                throw 'Unexpected fixture URL'
            }
            $config=[ordered]@{organization='contoso';projects=@();searchTerm='BUILD_REGION';matchMode='exact';caseSensitive=$false;includeRepositoryYaml=$false;authMode='environment-token';outputFormat='json'}
            $report=Invoke-AdoVariableSearch $config
            $report.summary.pipelinesDiscovered | Should -Be 2
            $report.summary.matchesFound | Should -Be 1
        }

        It 'applies repository and YAML path filters to configured pipeline files' {
            $script:filterRequests = [System.Collections.Generic.List[string]]::new()
            Mock Invoke-AdoRequest {
                $script:filterRequests.Add($Uri.ToString())
                if ($Uri.ToString() -match '/_apis/projects\?') { return [pscustomobject]@{Body=[pscustomobject]@{value=@([pscustomobject]@{id='p1';name='Project One'})};Headers=@{}} }
                if ($Uri.ToString() -match '/_apis/build/definitions') {
                    $definition=[pscustomobject]@{id=10;name='YAML CI';process=[pscustomobject]@{type=2;yamlFilename='/infra/azure-pipelines.yml'};repository=[pscustomobject]@{id='repo1';name='infra';defaultBranch='refs/heads/main'};variables=[pscustomobject]@{};variableGroups=@()}
                    return [pscustomobject]@{Body=[pscustomobject]@{value=@($definition)};Headers=@{}}
                }
                if ($Uri.ToString() -match '/_apis/distributedtask/variablegroups') { return [pscustomobject]@{Body=[pscustomobject]@{value=@()};Headers=@{}} }
                if ($Uri.ToString() -match '/_apis/git/repositories/repo1/items\?') {
                    $yamlContent=@'
variables:
  APP_MODE: canary
steps:
  - script: echo $(APP_MODE)
'@
                    return [pscustomobject]@{Body=[pscustomobject]@{content=$yamlContent};Headers=@{}}
                }
                throw 'Unexpected fixture URL'
            }
            $config=[ordered]@{organization='contoso';projects=@();repositories=@('INFRA');yamlPaths=@('/infra/azure-pipelines.yml');searchTerm='APP_MODE';matchMode='exact';caseSensitive=$false;includeRepositoryYaml=$true;authMode='environment-token';outputFormat='json'}
            $report=Invoke-AdoVariableSearch $config
            $report.scanStatus | Should -Be 'COMPLETED' -Because (($report.errors | ConvertTo-Json -Compress) + ' requests=' + ($script:filterRequests -join ' | '))
            $report.search.repositories | Should -Contain 'INFRA'
            $report.search.yamlPaths | Should -Contain '/infra/azure-pipelines.yml'
            $report.matches.matchType | Should -Contain 'yaml-variable-definition'
            $filtered=[ordered]@{}; foreach ($key in $config.Keys) { $filtered[$key]=$config[$key] }; $filtered.repositories=@('another-repo')
            $filteredReport=Invoke-AdoVariableSearch $filtered
            $filteredReport.scanStatus | Should -Be 'COMPLETED'
            $filteredReport.summary.resourcesFiltered | Should -Be 1
            $filteredReport.summary.matchesFound | Should -Be 0
        }

        It 'writes valid JSON/CSV without overwriting files or revealing values' {
            $temp=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
            $report=[pscustomobject]@{schemaVersion='1.0';scanStatus='PARTIALLY_COMPLETED';summary=[pscustomobject]@{matchesFound=1};matches=@([pscustomobject]@{organization='contoso';project='Payments';pipelineName='CI';pipelineId=1;pipelineType='yaml';pipelineQueueStatus='enabled';repository='repo';yamlPath='/azure-pipelines.yml';variableName='API_TOKEN';matchType='yaml-variable-reference';sourceResource='repository-yaml';inspectionStatus='inspected';visibility='secret-metadata-only';limitation='value withheld'})}
            try {
                $jsonPath=Join-Path $temp 'report.json'; $csvPath=Join-Path $temp 'matches.csv'; $summaryPath=Join-Path $temp 'summary.json'
                Write-AdoSearchReport -Report $report -Format json -OutputPath $jsonPath | Out-Null
                Write-AdoSearchReport -Report $report -Format csv -OutputPath $csvPath -JsonReportPath $summaryPath | Out-Null
                { Write-AdoSearchReport -Report $report -Format json -OutputPath $jsonPath } | Should -Throw '*overwrite*'
                $decoded=Get-Content -LiteralPath $jsonPath -Raw | ConvertFrom-Json
                $decoded.matches[0].variableName | Should -Be 'API_TOKEN'
                $csv=Get-Content -LiteralPath $csvPath -Raw
                $csv | Should -Match 'API_TOKEN'
                $csv | Should -Not -Match 'actual-secret-value'
                (Get-Content -LiteralPath $summaryPath -Raw | ConvertFrom-Json).scanStatus | Should -Be 'PARTIALLY_COMPLETED'
            } finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
}
