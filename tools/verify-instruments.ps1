# Reproduce a lost input and an identical omission on both platforms.
# The comparator must identify the exact observation, not just return any error.
$ErrorActionPreference = 'Stop'
$traces = 'artifacts/compatibility'
$wpf = Join-Path $traces 'Wpf.json'
$winui = Join-Path $traces 'WinUI.json'
$corrupt = Join-Path ([IO.Path]::GetTempPath()) ('avaron-negative-' + [guid]::NewGuid() + '.json')
$program = 'tools/PortVerifier/bin/Debug/net11.0-windows/PortVerifier.dll'
function Assert-TraceRejected([string]$Left, [string]$Right, [string]$Id) {
    $ErrorActionPreference = 'Continue'
    $result = & dotnet $program compare $Left $Right 2>&1
    if ($LASTEXITCODE -ne 1 -or ($result -join ' ') -notmatch [regex]::Escape('"id":"' + $Id + '"')) {
        throw "The comparator did not diagnose $Id correctly. $result"
    }
}
try {
    & dotnet $program compare $wpf $winui
    if ($LASTEXITCODE -ne 0) { throw 'Real traces failed the positive control.' }
    $sample = Get-Content -LiteralPath $wpf -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($sample.'input.values'[4] -ne 'abc') { throw 'No preserved text in input trace.' }
    $sample.'input.values'[4] = ''
    $sample | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $corrupt -Encoding UTF8
    Assert-TraceRejected $corrupt $winui 'input.values'
    $sample.'input.values'[4] = 'abc'
    $sample.PSObject.Properties.Remove('component.lifecycle')
    $sample | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $corrupt -Encoding UTF8
    Assert-TraceRejected $corrupt $corrupt 'component.lifecycle'
    Write-Host 'Comparator rejected lost input and missing lifecycle evidence.'
}
finally {
    if (Test-Path -LiteralPath $corrupt) { Remove-Item -LiteralPath $corrupt }
}
# GitHub's pwsh wrapper otherwise forwards the last expected rejection.
exit 0
