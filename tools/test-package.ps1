# Test the actual archive with its own feed and empty packages folder.
[CmdletBinding()]
param([switch]$IncludeEvidence)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $out = Join-Path (Get-Location) 'artifacts/packages'
    $stage = Join-Path (Get-Location) ('artifacts/nuget-test/' + [guid]::NewGuid().ToString('N'))
    $feed = Join-Path $stage 'feed'
    $cache = Join-Path $stage 'cache'
    $consumer = Join-Path $stage 'consumer'
    New-Item -ItemType Directory -Path $feed,$cache,$consumer -Force | Out-Null
    foreach ($name in @('Package.Consumer.csproj', 'Program.cs', 'Strings')) {
        Copy-Item -LiteralPath (Join-Path 'tests/Package.Consumer' $name) -Destination $consumer -Recurse
    }
    $project = 'src/Avaron.UI.Reactor/Avaron.UI.Reactor.csproj'
    $commit = git rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify package source.' }
    dotnet pack $project -c Release -o $feed --nologo "-p:RepositoryCommit=$commit" -p:ContinuousIntegrationBuild=true
    if ($LASTEXITCODE -ne 0) { throw 'Pack failed.' }
    $packages = @(Get-ChildItem -LiteralPath $feed -Filter '*.nupkg')
    if ($packages.Count -ne 1) { throw 'Expected one runtime package.' }
    $file = $packages[0]
    $archive = [IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $files = $archive.Entries.FullName
        foreach ($entry in @(
            'lib/net11.0-windows7.0/Avaron.UI.Reactor.dll',
            'analyzers/dotnet/cs/Avaron.UI.Reactor.Generators.dll',
            'analyzers/dotnet/cs/Avaron.UI.Reactor.Analyzers.dll',
            'buildTransitive/Avaron.UI.Reactor.targets',
            'README.md', 'THIRD-PARTY-NOTICES.md', 'docs/port-status.md',
            'third-party-licenses/Microsoft.UI.Reactor.MIT.txt', 'third-party-licenses/Reactor.Advanced.txt',
            'third-party-licenses/WPF-Samples.MIT.txt', 'third-party-licenses/Yoga.MIT.txt'
        )) {
            if ($files -cnotcontains $entry) { throw "Missing package entry $entry. Found $files" }
        }
        $reader = [IO.StreamReader]::new($archive.GetEntry('Avaron.UI.Reactor.nuspec').Open())
        try { $metadata = ([xml]$reader.ReadToEnd()).package.metadata } finally { $reader.Dispose() }
        if ($metadata.id -cne 'Avaron.UI.Reactor' -or $metadata.repository.commit -ne $commit) {
            throw 'Unexpected package ID or source revision.'
        }
        $deps = $metadata.SelectNodes(".//*[local-name()='dependency']")
        if ($deps.Count -ne 1 -or $deps[0].id -cne 'Microsoft.Web.WebView2' -or $deps[0].version -ne '1.0.3719.77') {
            throw 'Expected only the pinned WPF WebView2 SDK.'
        }
        $version = $metadata.version
    } finally { $archive.Dispose() }

    $symbols = Join-Path $feed ($file.BaseName + '.snupkg')
    $archive = [IO.Compression.ZipFile]::OpenRead($symbols)
    try {
        if (!$archive.GetEntry('lib/net11.0-windows7.0/Avaron.UI.Reactor.pdb')) { throw 'Missing portable PDB.' }
        $reader = [IO.StreamReader]::new($archive.GetEntry('Avaron.UI.Reactor.nuspec').Open())
        try { $symbolInfo = ([xml]$reader.ReadToEnd()).package.metadata } finally { $reader.Dispose() }
        if ($symbolInfo.repository.commit -ne $commit -or $symbolInfo.version -ne $version -or $symbolInfo.id -cne $metadata.id) {
            throw 'Symbols and runtime package do not refer to the same revision.'
        }
    } finally { $archive.Dispose() }

    $root = dotnet msbuild $project -nologo -getProperty:NuGetPackageRoot
    if ($LASTEXITCODE -ne 0) { throw 'Cannot locate the restored WebView2 package.' }
    $web = Join-Path $root.Trim() 'microsoft.web.webview2/1.0.3719.77/microsoft.web.webview2.1.0.3719.77.nupkg'
    Copy-Item -LiteralPath $web -Destination $feed
    $app = Join-Path $consumer 'Package.Consumer.csproj'
    $versionArg = "-p:ReactorPackageVersion=$version"
    dotnet restore $app $versionArg --source $feed --packages $cache --no-cache --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Clean local-only NuGet restore failed.' }
    dotnet build $app -c Release --no-restore $versionArg --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Package consumer build failed.' }
    $publish = Join-Path $stage 'published app'
    dotnet publish $app -c Release --no-build --no-restore --no-self-contained $versionArg -o $publish --nologo
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath (Join-Path $publish 'Strings/en-US/Resources.resw'))) {
        throw 'Published application is missing its localization resources.'
    }
    foreach ($program in @((Join-Path $consumer 'bin/Release/net11.0-windows/Package.Consumer.dll'), (Join-Path $publish 'Package.Consumer.dll'))) {
        $run = Start-Process dotnet -ArgumentList ('"' + $program + '"') -WindowStyle Hidden -PassThru
        if (!$run.WaitForExit(60000)) { $run.Kill(); throw 'Package consumer timed out.' }
        if ($run.ExitCode -ne 0) { throw "Package consumer failed with exit code $($run.ExitCode)." }
    }
    $bad = dotnet build $app -c Release --no-restore $versionArg -p:ExpectDiagnostic=true --nologo
    if ($LASTEXITCODE -eq 0 -or ($bad -join ' ') -notmatch 'error AVARONREACTORHOOK001') {
        throw "A conditional hook must fail with AVARONREACTORHOOK001. $bad"
    }
    Write-Host 'Passed isolated installation, publish, UI, generators, analyzer and symbol checks.'
    New-Item -ItemType Directory -Path $out -Force | Out-Null
    $bundle = Join-Path $out ($file.BaseName + '-verified.zip')
    if (Test-Path -LiteralPath $bundle) { Remove-Item -LiteralPath $bundle }
    $contents = @()
    foreach ($path in @($file.FullName, $symbols)) {
        Copy-Item -LiteralPath $path -Destination $out -Force
        $name = Split-Path $path -Leaf
        $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        "$hash  $name" | Set-Content -LiteralPath (Join-Path $out ($name + '.sha256')) -Encoding Ascii
        $contents += (Join-Path $out $name), (Join-Path $out ($name + '.sha256'))
        Write-Host "$name SHA256 $hash"
    }
    if ($IncludeEvidence) {
        $dir = 'artifacts/compatibility'
        $report = Get-Content -LiteralPath "$dir/report.json" -Raw -Encoding UTF8 | ConvertFrom-Json
        $lock = Get-Content -LiteralPath 'compatibility/upstream.lock.json' -Raw -Encoding UTF8 | ConvertFrom-Json
        $head = git rev-parse HEAD
        if ($LASTEXITCODE -or $head -ne $commit -or $report.commit -ne $commit -or
            $report.baseline.target.commit -ne $lock.target.commit -or $report.mode -notin 'full','release' -or
            !$report.observations.Count -or !$report.checks.Count -or
            ($report.observations | Where-Object { $_.status -ne 'both' }) -or
            ($report.checks | Where-Object { !$_.passed })) {
            throw 'Evidence must be a passing dual-host run on the package revision.'
        }
        $dirty = git status --porcelain
        if ($LASTEXITCODE) { throw 'Unable to check the source tree.' }
        if ($dirty -or $report.dirty) {
            Write-Warning 'Local changes detected. Skipping the evidence bundle for this development build.'
        } else {
            $contents += 'index.html','report.json','summary.md','Wpf.json','WinUI.json','signature-gaps.csv' |
                ForEach-Object { Join-Path $dir $_ }
            $contents += 'docs/package/README.md','docs/port-status.md','compatibility/upstream.lock.json','compatibility/signature-baseline.json'
            $zip = Join-Path $stage 'verified.zip'
            Compress-Archive -LiteralPath $contents -DestinationPath $zip
            Move-Item -LiteralPath $zip -Destination $bundle
            Write-Host "NuGet packages and dual-host evidence: $bundle"
        }
    }
} finally {
    Pop-Location
}
exit 0
