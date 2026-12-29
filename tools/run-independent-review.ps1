[CmdletBinding()]
param(
    [string]$OutputDirectory = 'artifacts/independent-review',
    [string]$ReportPath = 'artifacts/compatibility/report.json',
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$previousOutput = $env:AVARON_REVIEW_OUTPUT
$previousTelemetry = $env:DOTNET_CLI_TELEMETRY_OPTOUT
Push-Location $root
try {
    $output = [IO.Path]::GetFullPath($OutputDirectory)
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    foreach ($platform in @('Wpf', 'WinUI')) {
        $project = "tests/Compatibility.$platform"
        $properties = @(if ($platform -eq 'WinUI') { '-p:Platform=x64' })
        if (!$NoBuild) {
            & dotnet build $project -v:q @properties
            if ($LASTEXITCODE -ne 0) { throw "Build failed for $platform." }
        }
        $trace = Join-Path $output "$platform.trace.json"
        $env:AVARON_REVIEW_OUTPUT = Join-Path $output "$platform.review.json"
        Remove-Item -LiteralPath $env:AVARON_REVIEW_OUTPUT -ErrorAction SilentlyContinue
        & dotnet run --no-build --project $project @properties -- $trace
        if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $env:AVARON_REVIEW_OUTPUT)) {
            throw "Review output missing for $platform."
        }
    }

    $wpf = Get-Content -Raw (Join-Path $output 'Wpf.review.json') | ConvertFrom-Json -AsHashtable
    $winui = Get-Content -Raw (Join-Path $output 'WinUI.review.json') | ConvertFrom-Json -AsHashtable
    $differences = @()
    foreach ($key in @($wpf.Keys + $winui.Keys | Sort-Object -Unique)) {
        $actual = @($wpf[$key])
        $reference = @($winui[$key])
        if ($actual.Count -ne $reference.Count -or
            (ConvertTo-Json -InputObject $actual -Compress) -cne (ConvertTo-Json -InputObject $reference -Compress)) {
            $differences += [pscustomobject]@{ Case = $key; Wpf = $actual; WinUI = $reference }
        }
        else {
            Write-Host "MATCH $key"
        }
    }
    $differences | ConvertTo-Json -Depth 10 | Set-Content -Encoding utf8 (Join-Path $output 'differences.json')
    foreach ($difference in $differences) { Write-Host "DIFFERENT $($difference.Case)" }
    $report = [IO.Path]::GetFullPath($ReportPath)
    if (!(Test-Path -LiteralPath $report)) { throw "Run verify.cmd full to create $report." }
    & dotnet run --project tools/ReviewLedger -- $report (Join-Path $output 'Wpf.review.metadata.json') (Join-Path $output 'WinUI.review.metadata.json') (Join-Path $output 'Wpf.review.modifiers.json') (Join-Path $output 'WinUI.review.modifiers.json') (Join-Path $output 'Wpf.review.specific-modifiers.json') (Join-Path $output 'WinUI.review.specific-modifiers.json') $output
    if ($LASTEXITCODE -ne 0) { throw 'Review ledger generation failed.' }
    $ledger = Get-Content -Raw (Join-Path $output 'summary.json') | ConvertFrom-Json
    if ($differences.Count -gt 0 -or $ledger.modifierCounts.'different-observed' -gt 0) { exit 1 }
}
finally {
    $env:AVARON_REVIEW_OUTPUT = $previousOutput
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = $previousTelemetry
    Pop-Location
}
