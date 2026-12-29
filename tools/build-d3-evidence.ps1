[CmdletBinding()]
param(
    [switch]$UseExistingCoverage,
    [string]$ReportPath = 'artifacts/compatibility/report.json',
    [string]$OutputDirectory = 'artifacts/independent-review'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$previousTelemetry = $env:DOTNET_CLI_TELEMETRY_OPTOUT
Push-Location $root
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    if (!(Test-Path -LiteralPath $ReportPath)) { throw 'Run verify.cmd full first.' }
    $started = [DateTime]::UtcNow
    if (!$UseExistingCoverage) {
        & (Join-Path $PSScriptRoot 'run-upstream-d3-review.ps1')
        if (!$?) { throw 'D3 tests failed.' }
    }
    $coverage = @()
    foreach ($platform in @('Wpf', 'WinUI')) {
        $directory = "artifacts/port-dev/d3-review/results-$platform"
        $file = Get-ChildItem -LiteralPath $directory -Recurse -Filter '*cobertura.xml' |
            Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
        if (!$file -or (!$UseExistingCoverage -and $file.LastWriteTimeUtc -lt $started)) {
            throw "Current coverage missing for $platform."
        }
        $coverage += $file.FullName
    }
    & dotnet run --project tools/ReviewSourceEvidence -- $root $ReportPath @coverage $OutputDirectory
    if ($LASTEXITCODE -ne 0) { throw 'D3 source evidence generation failed.' }
    if ($UseExistingCoverage) { Write-Warning 'Existing coverage was reused. It may not represent the current checkout.' }
}
finally {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = $previousTelemetry
    Pop-Location
}
