# Reproduce a lost input and an identical omission on both platforms.
# The comparator must identify the exact observation, not just return any error.
$ErrorActionPreference = 'Stop'
$traces = 'artifacts/compatibility'
$wpf = Join-Path $traces 'Wpf.json'
$winui = Join-Path $traces 'WinUI.json'
$corrupt = Join-Path ([IO.Path]::GetTempPath()) ('avaron-negative-' + [guid]::NewGuid() + '.json')
$program = 'tools/PortVerifier/bin/Debug/net11.0-windows/PortVerifier.dll'
$report = Get-Content -LiteralPath (Join-Path $traces 'report.json') -Encoding UTF8 -Raw | ConvertFrom-Json
$api = @($report.rows | Where-Object {
    $_.delta -ne 'removed' -and $_.entry.section -notin @('Specifications', 'Projects', 'Test projects')
})
if (!$api.Count -or @($api | Where-Object { $_.shape -eq 'unassessed' }).Count) {
    throw 'Missing API signature analysis.'
}
foreach ($member in @(
    @{Owner='record ButtonElement'; Signature='Action OnClick { get; init; }'},
    @{Owner='record AsyncValue<T>.Data<T>'; Signature='new(T Value)'}
)) {
    $matchesForOwner = @($api | Where-Object {
        $_.entry.section -eq 'Public types' -and $_.entry.owner -ceq $member.Owner -and
        $_.entry.signature -ceq $member.Signature -and $_.shape -eq 'match'
    })
    if ($matchesForOwner.Count -ne 1) { throw "Missing member signature on $($member.Owner)." }
}
Write-Host "Checked coverage of $($api.Count) API entries and public member matching."
$gaps = @(Import-Csv -LiteralPath (Join-Path $traces 'signature-gaps.csv') -Encoding UTF8)
$expectedGaps = @($api | Where-Object { $_.shape -in 'missing','different' })
if ($gaps.Count -ne $expectedGaps.Count) { throw 'Incomplete signature gap export.' }
for ($i = 0; $i -lt $gaps.Count; $i++) {
    if ($gaps[$i].Line -ne [string]$expectedGaps[$i].entry.line -or $gaps[$i].Status -cne $expectedGaps[$i].shape) {
        throw "Gap export does not match the report at row $i."
    }
}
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
    $sample = Get-Content -LiteralPath $wpf -Raw -Encoding UTF8 | ConvertFrom-Json
    $sample.'advanced.docking'[3] = 'alpha'
    $sample | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $corrupt -Encoding UTF8
    Assert-TraceRejected $corrupt $corrupt 'advanced.docking'
    Write-Host 'Comparator rejected lost input, missing lifecycle evidence and the same wrong active document on both hosts.'
}
finally {
    if (Test-Path -LiteralPath $corrupt) { Remove-Item -LiteralPath $corrupt }
}
# GitHub's pwsh wrapper otherwise forwards the last expected rejection.
exit 0
