[CmdletBinding()]
param(
    [string]$OutputDirectory = 'artifacts/independent-review',
    [string]$ReportPath = 'artifacts/compatibility/report.json'
)

$ErrorActionPreference = 'Stop'
$previousTelemetry = $env:DOTNET_CLI_TELEMETRY_OPTOUT
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $output = [IO.Path]::GetFullPath($OutputDirectory)
    $report = [IO.Path]::GetFullPath($ReportPath)
    $wpf = Join-Path $output 'Wpf.review.record-properties.json'
    $winui = Join-Path $output 'WinUI.review.record-properties.json'
    foreach ($file in @($report, $wpf, $winui)) {
        if (!(Test-Path -LiteralPath $file)) {
            throw "Missing $file. Run verify.cmd full and tools/run-independent-review.ps1 first."
        }
    }
    & dotnet run --project tools/ReviewModifierSource -- records (Get-Location).Path $report $wpf $winui $output
    if ($LASTEXITCODE -ne 0) { throw 'Record source evidence generation failed.' }
    $summary = Get-Content -Raw (Join-Path $output 'record-property-summary.json') | ConvertFrom-Json
    if (!$summary.reportMatchesSource) {
        Write-Warning 'The report is dirty or belongs to a different commit. Regenerate the report before using this evidence for acceptance.'
    }
}
finally {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = $previousTelemetry
    Pop-Location
}
