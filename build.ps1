# Builds bin\RCTNUnitSpawner.dll against the game's own assemblies (Unity 5.2 / .NET 3.5 profile).
param(
    [string]$GameDir = "C:\Users\natal\Desktop\Right Click to Necromance"
)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc  = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$M    = Join-Path $GameDir "RCTN_Data\Managed"
$B    = Join-Path $here "deps\BepInEx_x86\BepInEx\core\BepInEx.dll"
if (-not (Test-Path $B)) { $B = Join-Path $GameDir "BepInEx\core\BepInEx.dll" }
New-Item -ItemType Directory -Force (Join-Path $here "bin") | Out-Null
& $csc /noconfig /nostdlib+ /target:library /optimize+ "/out:$here\bin\RCTNUnitSpawner.dll" `
    "/r:$M\mscorlib.dll" "/r:$M\System.dll" "/r:$M\System.Core.dll" "/r:$M\UnityEngine.dll" `
    "/r:$M\Assembly-CSharp.dll" "/r:$M\Assembly-CSharp-firstpass.dll" "/r:$B" "$here\src\RCTNUnitSpawner.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Built $here\bin\RCTNUnitSpawner.dll"
