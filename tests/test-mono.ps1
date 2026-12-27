param([string]$GameDir = "E:\Steam\steamapps\common\For The King II")
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root 'out'
$dll = Join-Path $root 'FTK2Cheat.dll'
$managed = Join-Path $GameDir 'For The King II_Data\Managed'
$core = Join-Path $GameDir 'BepInEx\core'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -Path $outDir -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath $dll -Destination "$outDir\FTK2Cheat.dll" -Force
& $csc /nologo /platform:x64 "/out:$outDir\MonoHost.exe" "$PSScriptRoot\MonoHost.cs"
if ($LASTEXITCODE -ne 0) { throw 'MonoHost compilation failed' }
& $csc /nologo /codepage:65001 "/r:$core\0Harmony.dll" "/r:$dll" "/r:$managed\FTK2.dll" "/r:$managed\netstandard.dll" "/r:$managed\UnityEngine.CoreModule.dll" "/out:$outDir\Probe.exe" "$PSScriptRoot\Probe.cs"
if ($LASTEXITCODE -ne 0) { throw 'Probe compilation failed' }
$originalPath = $env:PATH
try {
    $env:PATH = "$GameDir\MonoBleedingEdge\EmbedRuntime;$originalPath"
    & "$outDir\MonoHost.exe" $managed "$GameDir\MonoBleedingEdge\etc" $core "$outDir\Probe.exe"
    if ($LASTEXITCODE -ne 0) { throw 'Unity Mono patch registration failed' }
} finally { $env:PATH = $originalPath }
