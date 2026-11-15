param([string]$ProjectRoot = 'C:\Users\Efeak\Documents\VA_GIt\VA')
$ErrorActionPreference = 'Stop'
$project = [IO.Path]::GetFullPath($ProjectRoot)
$assetRoot = Join-Path $project 'Assets'
$destination = Join-Path $assetRoot 'VAGeneratorWiring'
if (-not (Test-Path -LiteralPath (Join-Path $project 'ProjectSettings\ProjectVersion.txt'))) {
    throw 'ProjectRoot must be the Unity folder containing Assets and ProjectSettings.'
}
if (Test-Path -LiteralPath $destination) { throw 'Assets/VAGeneratorWiring already exists. Nothing overwritten. Inspect the existing installation first.' }
$lockPath = Join-Path $project 'Temp\UnityLockfile'
if (Test-Path -LiteralPath $lockPath) {
    try { $lock = [IO.File]::Open($lockPath,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::None); $lock.Dispose() }
    catch { throw 'Close this Unity project before installing files, then run again.' }
}
# Reject changed integration APIs instead of guessing or overwriting a newer working system.
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'INSPECTED_PROJECT.json') -Raw | ConvertFrom-Json
foreach ($entry in $manifest.files) {
    $path = Join-Path $project $entry.path
    if (-not (Test-Path -LiteralPath $path)) { throw "Required existing script missing: $($entry.path)" }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.sha256) {
        throw "Existing script changed since inspection: $($entry.path). Recheck compatibility before installing. Nothing copied."
    }
}
$source = Join-Path $PSScriptRoot 'Assets\VAGeneratorWiring'
if (-not (Test-Path -LiteralPath (Join-Path $source 'Runtime\GeneratorPuzzleState.cs'))) { throw 'Extract the entire ZIP before running this installer.' }
$backup = Join-Path $project ('GeneratorPuzzle_Backups\' + (Get-Date -Format 'yyyyMMdd_HHmmss_fff'))
New-Item -ItemType Directory -Path $backup | Out-Null
$scene = Join-Path $project 'Assets\_Recovery\0 (1).unity'
if (Test-Path -LiteralPath $scene) {
    Copy-Item -LiteralPath $scene -Destination (Join-Path $backup 'Mountain_Before_Generator.unity')
    if (Test-Path -LiteralPath ($scene + '.meta')) { Copy-Item -LiteralPath ($scene + '.meta') -Destination (Join-Path $backup 'Mountain_Before_Generator.unity.meta') }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'INSPECTED_PROJECT.json') -Destination $backup
Copy-Item -LiteralPath $source -Destination $destination -Recurse
foreach ($file in Get-ChildItem -LiteralPath $source -File -Recurse) {
    $relative = $file.FullName.Substring($source.Length + 1)
    if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath (Join-Path $destination $relative)).Hash) {
        throw "Copy verification failed: $relative. Existing scripts were not changed."
    }
}
Write-Host 'Puzzle 3 files installed. Existing gameplay scripts were not replaced.'
Write-Host 'Open Assets/_Recovery/0 (1).unity in Unity. Wait for compilation.'
Write-Host 'Run Tools > VA > Generator Wiring > Install In Mountain Map, then save the scene.'
Write-Host "Scene backup: $backup"
