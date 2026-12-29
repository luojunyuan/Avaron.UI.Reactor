[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$previousTelemetry = $env:DOTNET_CLI_TELEMETRY_OPTOUT
Push-Location $root
try {
    $lock = Get-Content -Raw compatibility/upstream.lock.json | ConvertFrom-Json
    $upstream = 'upstream/Microsoft.UI.Reactor'
    $head = & git -C $upstream rev-parse HEAD
    $dirty = & git -C $upstream status --porcelain --untracked-files=normal
    if ($LASTEXITCODE -ne 0 -or $head -ne $lock.target.commit -or $dirty) {
        throw 'The upstream checkout must match the clean locked commit.'
    }
    $names = @(Get-Content compatibility/review-d3-files.txt | Where-Object { $_ })
    if ($names.Count -eq 0 -or @($names | Sort-Object -Unique).Count -ne $names.Count) {
        throw 'The D3 test manifest is empty or contains duplicates.'
    }
    foreach ($platform in @('WinUI', 'Wpf')) {
        $directory = "artifacts/port-dev/d3-review/$platform"
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
        $unexpected = @(Get-ChildItem -LiteralPath $directory -Filter '*.cs' | Where-Object { $_.Name -notin $names })
        if ($unexpected.Count -gt 0) { throw "Unexpected generated sources in $directory." }
        foreach ($name in $names) {
            if ($name -notmatch '^[A-Za-z0-9]+Tests\.cs$') { throw "Invalid test name: $name" }
            $source = "tests/Reactor.Tests/D3/$name"
            $lines = & git -C $upstream show "${head}:$source"
            if ($LASTEXITCODE -ne 0) { throw "Cannot read $source from $head." }
            $content = $lines -join [Environment]::NewLine
            if (!$content.Contains('using Microsoft.UI.Reactor.Charting.D3;')) {
                throw "Expected D3 import missing in $source."
            }
            if ($platform -eq 'Wpf') {
                $content = $content.Replace('using Microsoft.UI.Reactor.Charting.D3;', 'using Avaron.UI.Reactor.Charting.D3;')
            }
            $content = [regex]::Replace($content, '\[CulturedFact\(new\[\] \{ "([A-Za-z-]+)" \}\)\]', '[Fact, ReviewCulture("$1")]')
            if ($content.Contains('[CulturedFact(')) { throw "Unrecognized culture attribute in $source." }
            Set-Content -LiteralPath (Join-Path $directory $name) -Value $content -Encoding utf8
        }
    }
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    foreach ($platform in @('WinUI', 'Wpf')) {
        $results = "artifacts/port-dev/d3-review/results-$platform"
        if ($platform -eq 'WinUI') {
            $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
            $msbuild = if (Test-Path -LiteralPath $vswhere) {
                & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\amd64\MSBuild.exe' | Select-Object -First 1
            }
            if ($msbuild) {
                & $msbuild "tests/Review.D3.WinUI/Review.D3.WinUI.csproj" -restore -p:Platform=x64 -nologo -v:q
                if ($LASTEXITCODE -ne 0) { throw 'WinUI build failed.' }
                & dotnet test 'tests/Review.D3.WinUI' -p:Platform=x64 --no-build --no-restore --settings 'tests/Review.D3/coverage.runsettings' --collect 'Code Coverage' --logger 'trx;LogFileName=review.trx' --results-directory $results -v:q
            }
            else {
                & dotnet test 'tests/Review.D3.WinUI' -p:Platform=x64 --settings 'tests/Review.D3/coverage.runsettings' --collect 'Code Coverage' --logger 'trx;LogFileName=review.trx' --results-directory $results -v:q
            }
        }
        else {
            & dotnet test 'tests/Review.D3.Wpf' --settings 'tests/Review.D3/coverage.runsettings' --collect 'Code Coverage' --logger 'trx;LogFileName=review.trx' --results-directory $results -v:q
        }
        if ($LASTEXITCODE -ne 0) { throw "D3 review tests failed for $platform. See $results." }
        [xml]$trx = Get-Content -Raw (Join-Path $results 'review.trx')
        $counters = $trx.SelectSingleNode("//*[local-name()='Counters']")
        # 755 pinned upstream cases and six local coverage cases.
        if (!$counters -or [int]$counters.total -ne 761 -or [int]$counters.passed -ne 761 -or
            [int]$counters.failed -ne 0 -or [int]$counters.notExecuted -ne 0) {
            throw "Unexpected D3 test results for $platform. See $results."
        }
    }
}
finally {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = $previousTelemetry
    Pop-Location
}
