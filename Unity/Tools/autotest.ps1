# Builds the Windows player (optionally rebuilding the scene) and runs the automated play-through.
# Usage: .\autotest.ps1 [-Scene]
param([switch]$Scene)
$tools = $PSScriptRoot
$proj = Resolve-Path (Join-Path $tools "..\BoxBoxBox")
$method = if ($Scene) { "BoxBoxBox.EditorTools.BBBBuild.RebuildSceneAndPlayer" } else { "BoxBoxBox.EditorTools.BBBBuild.BuildWindows" }
& (Join-Path $tools "unity-batch.ps1") $method | Select-String "\[BBB\]|error CS" | ForEach-Object { $_.Line }
$out = Join-Path $proj "Logs\autotest"
Remove-Item -Recurse -Force $out -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $out | Out-Null
$exe = Join-Path $proj "Builds\Win\BoxBoxBox.exe"
$p = Start-Process -FilePath $exe -ArgumentList @("-bbbautotest", "-bbbout", "`"$out`"", "-screen-fullscreen", "0", "-screen-width", "1600", "-screen-height", "900", "-logFile", "`"$out\player.log`"") -PassThru
if (-not $p.WaitForExit(420000)) { $p.Kill(); "TIMEOUT" }
Get-Content (Join-Path $out "autotest.log") -Encoding UTF8
Select-String -Path (Join-Path $out "player.log") -Pattern "Exception" | Select-Object -First 8 | ForEach-Object { $_.Line }
