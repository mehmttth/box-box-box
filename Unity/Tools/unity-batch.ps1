# Runs a static editor method of the BoxBoxBox project in batch mode.
# Usage: .\unity-batch.ps1 BoxBoxBox.EditorTools.BBBDiagnostics.DumpModels
param([Parameter(Mandatory=$true)][string]$Method, [switch]$NoGraphics)
$unity = "C:\Program Files\Unity 6000.7.1f1\Editor\Unity.exe"
$proj  = Join-Path $PSScriptRoot "..\BoxBoxBox" | Resolve-Path
$log   = Join-Path $proj "Logs\batch-$($Method.Split('.')[-1]).log"
$args  = @("-batchmode", "-quit", "-projectPath", "`"$proj`"", "-executeMethod", $Method, "-logFile", "`"$log`"")
if ($NoGraphics) { $args += "-nographics" }
$p = Start-Process -FilePath $unity -ArgumentList $args -PassThru -Wait
Write-Output "exit=$($p.ExitCode) log=$log"
Select-String -Path $log -Pattern "error CS|\[BBB\]|Exception|Error:" | Select-Object -First 60 | ForEach-Object { $_.Line }
exit $p.ExitCode
