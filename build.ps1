param(
    [string]$GameDir = "E:\Steam\steamapps\common\For The King II",
    [switch]$Install
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src\FTK2Cheat.cs"
$outDir = Join-Path $root "out"
$out = Join-Path $outDir "FTK2Cheat.dll"
$managed = Join-Path $GameDir "For The King II_Data\Managed"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$refs = @(
    "$GameDir\BepInEx\core\BepInEx.dll",
    "$GameDir\BepInEx\core\0Harmony.dll",
    "$managed\UnityEngine.CoreModule.dll",
    "$managed\UnityEngine.IMGUIModule.dll",
    "$managed\Unity.InputSystem.dll",
    "$managed\UnityEngine.TextRenderingModule.dll",
    "$managed\UnityEngine.dll",
    "$managed\netstandard.dll",
    "$managed\FTK2.dll"
)

$args = @("/nologo", "/codepage:65001", "/target:library", "/out:$out")
foreach ($r in $refs) { $args += "/r:$r" }
$args += $src

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "compile failed: $LASTEXITCODE" }

Write-Host "built $out"

if ($Install) {
    $pluginDir = Join-Path $GameDir "BepInEx\plugins\FTK2Cheat"
    New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
    Copy-Item -Force $out (Join-Path $pluginDir "FTK2Cheat.dll")
    Write-Host "installed to $pluginDir"
}
