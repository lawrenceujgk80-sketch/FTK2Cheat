param([string]$GameDir = "E:\Steam\steamapps\common\For The King II")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root "out"
$managed = Join-Path $GameDir "For The King II_Data\Managed"
$langs = Join-Path $GameDir "For The King II_Data\StreamingAssets\Assets\Configs\JSON~\Langs"
$core = Join-Path $GameDir "BepInEx\core"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& (Join-Path $root "build.ps1") -GameDir $GameDir
& $csc /nologo /codepage:65001 "/r:$outDir\FTK2Cheat.dll" "/r:$managed\FTK2.dll" "/r:$managed\SerializedSortedDictionary.dll" "/r:$managed\netstandard.dll" "/r:$managed\UnityEngine.UIElementsModule.dll" "/r:$managed\UnityEngine.CoreModule.dll" /r:System.Web.Extensions.dll "/out:$outDir\Test.exe" "$PSScriptRoot\Test.cs"
if ($LASTEXITCODE -ne 0) { throw "Test compilation failed" }
& "$outDir\Test.exe" $outDir $managed $core $langs
if ($LASTEXITCODE -ne 0) { throw "Regression test failed" }
