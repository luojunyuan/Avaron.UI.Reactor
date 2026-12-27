[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$TaskId,
    [Parameter(Mandatory=$true)][string]$Base,
    [switch]$CommittedOnly
)

$ErrorActionPreference = 'Stop'
if ($Base -notmatch '^[a-f0-9]{40}$') { throw 'Base must be an immutable commit ID.' }
if ($TaskId -cnotmatch '^[A-Z0-9]+(-[A-Z0-9]+)+$') { throw 'Use the exact task ID from compatibility/tasks.json.' }
$source = & git show "${Base}:compatibility/tasks.json"
if ($LASTEXITCODE -ne 0) { throw 'Cannot read the task list at the base commit.' }
$tasks = ($source -join [Environment]::NewLine) | ConvertFrom-Json
$matching = @($tasks | Where-Object { $_.id -ceq $TaskId })
if ($matching.Count -ne 1 -or @($matching[0].observations).Count -eq 0) {
    throw "Unassigned task or no approved scenarios for $TaskId."
}
$allowed = @($matching[0].scope | ForEach-Object { 'src/Avaron.UI.Reactor/' + $_ })
if ($CommittedOnly) {
    $files = @(& git diff --no-renames --name-only $Base HEAD)
} else {
    $files = @(& git diff --no-renames --name-only $Base)
    if ($LASTEXITCODE -ne 0) { throw 'Cannot enumerate worktree changes.' }
    $files += @(& git ls-files --others --exclude-standard)
}
if ($LASTEXITCODE -ne 0) { throw 'Cannot enumerate task changes.' }
foreach ($path in $files) {
    $inScope = $false
    foreach ($rule in $allowed) {
        if (($rule.EndsWith('/') -and $path.StartsWith($rule, [StringComparison]::Ordinal)) -or $path -ceq $rule) {
            $inScope = $true
        }
    }
    if (!$inScope -or !$path.EndsWith('.cs', [StringComparison]::Ordinal)) {
        throw "Outside the approved source files for ${TaskId}: $path"
    }
}
Write-Host "$TaskId scope OK ($($files.Count) files)."
