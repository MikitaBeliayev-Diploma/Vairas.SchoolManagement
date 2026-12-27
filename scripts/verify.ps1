param(
    [string]$Configuration = 'Release',
    [switch]$SkipIntegration
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

# Reads the line coverage of one assembly from the report the coverage collector wrote under $results.
function Get-LineCoverage([string]$results, [string]$assembly) {
    # TRX also copies attachments under <machine>/In; read the collector output, once.
    $reports = @(Get-ChildItem -LiteralPath $results -Directory | ForEach-Object {
        Get-ChildItem -LiteralPath $_.FullName -File -Filter coverage.cobertura.xml
    })
    if ($reports.Count -ne 1) { throw "Expected exactly one fresh coverage report in $results." }
    [xml]$report = Get-Content -Raw -LiteralPath $reports[0].FullName
    $package = @($report.coverage.packages.package | Where-Object name -eq $assembly)
    if ($package.Count -ne 1) { throw "The whole $assembly assembly must be present in coverage." }
    $rate = [double]::Parse($package[0].'line-rate', [Globalization.CultureInfo]::InvariantCulture)
    return [Math]::Round(100 * $rate, 2)
}

Push-Location $root
try {
    # The integration tests start Authentication and User Management from the sources next to this repository.
    $siblings = (Test-Path '../Vairas.Authentication/Vairas.Authentication/Vairas.Authentication.csproj') -and
        (Test-Path '../Vairas.UserManagement/Vairas.UserManagement/Vairas.UserManagement.csproj')
    if (!$SkipIntegration -and !$siblings) {
        throw 'Full integration verification needs sibling Authentication and User Management sources. Use -SkipIntegration for standalone build/unit verification.'
    }

    # Every run writes into a folder of its own, so a report of an earlier run is never taken for a fresh one.
    $run = Join-Path $root ('evidence/run-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Force -Path $run | Out-Null

    dotnet restore Vairas.SchoolManagement.slnx
    if ($LASTEXITCODE -ne 0) { throw 'Restore or NuGet security audit failed.' }
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'EF tool restore failed.' }
    dotnet build Vairas.SchoolManagement.slnx --no-restore -c $Configuration --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    dotnet ef migrations has-pending-model-changes --project Vairas.SchoolManagement.Persistence --startup-project Vairas.SchoolManagement.Persistence --no-build --configuration $Configuration
    if ($LASTEXITCODE -ne 0) { throw 'EF model differs from migration snapshot.' }

    # Unit tests need no Docker: Domain and Business have their own projects, the API project has a few of its own.
    dotnet test Vairas.SchoolManagement.Domain.Tests -c $Configuration --no-build --no-restore --settings coverage.runsettings --collect:'XPlat Code Coverage' --logger 'trx;LogFileName=unit.trx' --results-directory (Join-Path $run 'domain')
    if ($LASTEXITCODE -ne 0) { throw 'Domain unit tests failed.' }
    dotnet test Vairas.SchoolManagement.Business.Tests -c $Configuration --no-build --no-restore --settings coverage.runsettings --collect:'XPlat Code Coverage' --logger 'trx;LogFileName=unit.trx' --results-directory (Join-Path $run 'business')
    if ($LASTEXITCODE -ne 0) { throw 'Business unit tests failed.' }
    dotnet test Vairas.SchoolManagement.Tests -c $Configuration --no-build --no-restore --filter 'TestCategory=Unit' --logger 'trx;LogFileName=unit.trx' --results-directory (Join-Path $run 'api-unit')
    if ($LASTEXITCODE -ne 0) { throw 'API unit tests failed.' }

    # Each layer is measured by its own unit tests: Domain by Domain.Tests, Business by Business.Tests.
    $metrics = [ordered]@{
        'Vairas.SchoolManagement.Business' = Get-LineCoverage (Join-Path $run 'business') 'Vairas.SchoolManagement.Business'
        'Vairas.SchoolManagement.Domain'   = Get-LineCoverage (Join-Path $run 'domain') 'Vairas.SchoolManagement.Domain'
    }
    foreach ($name in $metrics.Keys) {
        if ($metrics[$name] -lt 70) { throw "Unit coverage below 70% for ${name}: $($metrics[$name])" }
        Write-Output "Unit-test line coverage of ${name}: $($metrics[$name])%"
    }

    $integration = 'NOT RUN'
    if ($SkipIntegration) {
        Write-Output 'Integration tests NOT RUN: standalone verification requested.'
    } else {
        # The API over HTTP on PostgreSQL in a container, with Authentication and User Management running beside it.
        dotnet test Vairas.SchoolManagement.Tests -c $Configuration --no-build --no-restore --filter 'TestCategory=Integration' --logger 'trx;LogFileName=integration.trx' --results-directory (Join-Path $run 'integration')
        if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL/HTTP integration tests failed.' }
        $integration = 'PASSED'
    }

    @{
        verifiedAt            = (Get-Date).ToUniversalTime().ToString('o')
        unitCoverage          = $metrics
        integration           = $integration
        siblingServiceSources = $siblings
    } | ConvertTo-Json -Depth 6 | Set-Content -Encoding UTF8 (Join-Path $run 'verification-summary.json')
    Write-Output "Verification passed. Evidence: $run"
} finally { Pop-Location }
