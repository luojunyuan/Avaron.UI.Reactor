[CmdletBinding()]
param(
    [Parameter(Position=0)]
    [ValidateSet('inventory', 'task', 'wpf', 'full', 'release', 'compare', 'upgrade', 'package')]
    [string]$Mode = 'full',
    [Parameter(Position=1, ValueFromRemainingArguments=$true)]
    [string[]]$Arguments = @()
)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $package = $Mode -eq 'package'
    if ($package) { $Mode = 'full' }
    if ($Mode -in @('inventory', 'wpf', 'full', 'release')) {
        foreach ($artifact in @('index.html', 'report.json', 'summary.md', 'Wpf.json', 'WinUI.json', 'signature-gaps.csv', 'signature-baseline.next.json')) {
            $file = Join-Path 'artifacts/compatibility' $artifact
            if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
        }
    }
    $reference = 'upstream/Microsoft.UI.Reactor'
    $lock = Get-Content -LiteralPath 'compatibility/upstream.lock.json' -Raw -Encoding UTF8 | ConvertFrom-Json
    if (!(Test-Path -LiteralPath "$reference/.git")) {
        & git -c core.longpaths=true submodule update --init --depth 1 -- $reference
        if ($LASTEXITCODE -ne 0) { throw 'Unable to initialize the reference checkout.' }
    }
    foreach ($pin in @($lock.previous, $lock.target)) {
        $ref = "refs/tags/$($pin.tag)"
        & git -C $reference show-ref --verify --quiet $ref
        if ($LASTEXITCODE -ne 0) {
            & git -C $reference fetch --no-tags --depth=1 origin "${ref}:$ref"
            if ($LASTEXITCODE -ne 0) { throw "Could not fetch $ref." }
        }
    }
    $runUi = $Mode -in @('wpf', 'full', 'release')
    $project = if ($runUi) { 'Avaron.UI.Reactor.slnx' } else { 'tools/PortVerifier' }
    & dotnet build $project --nologo -v:q
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    & dotnet run --project tools/PortVerifier --no-build -- $Mode.ToLowerInvariant() @Arguments
    if ($LASTEXITCODE -eq 0 -and $package) { & ./tools/test-package.ps1 -IncludeEvidence }
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
