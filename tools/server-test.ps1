# A dedicated test server for WildFauna (development only), next to run-test.ps1.
#   .\server-test.ps1 -Action start [-Fresh]   start an own valheim_server.exe (port 2476) with BepInEx + Jotunn + WildFauna
#   .\server-test.ps1 -Action stop             stop it again - only the process this script started (by PID)
#   .\server-test.ps1 -Action status
# - Own profile and save folder under $env:TEMP\wildfauna-test; other servers on this machine are never touched.
# - The server's WildFauna settings differ from the defaults on purpose (fast breeding, world spawns off, spawn
#   multiplier 0.37), so the client test can see that they arrive.
param([ValidateSet("start", "stop", "status")][string]$Action = "status", [switch]$Fresh, [int]$Port = 2476,
      [string]$Password = "faunatest42", [switch]$NoMod)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$tp = Join-Path $env:TEMP "wildfauna-test"
$prof = Join-Path $tp "server-profile"
$save = Join-Path $tp "server-save"
$log = Join-Path $tp "server.log"
$pidFile = Join-Path $tp "server.pid"
$exe = "C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server\valheim_server.exe"

function Get-Own {
    if (-not (Test-Path $pidFile)) { return $null }
    $id = [int](Get-Content $pidFile -Raw)
    $p = Get-Process -Id $id -ErrorAction SilentlyContinue
    if ($p -and $p.ProcessName -eq "valheim_server") { return $p }
    return $null
}

if ($Action -eq "status") {
    $p = Get-Own
    if ($p) { Write-Host "own server running, PID $($p.Id), since $($p.StartTime)" } else { Write-Host "own server not running" }
    exit 0
}
if ($Action -eq "stop") {
    $p = Get-Own
    if ($p) { Stop-Process -Id $p.Id -Force; $p.WaitForExit(15000) | Out-Null; Write-Host "stopped own server PID $($p.Id)" } else { Write-Host "own server not running" }
    Remove-Item $pidFile -ErrorAction SilentlyContinue
    exit 0
}

if (Get-Own) { Write-Host "own server already running" -ForegroundColor Yellow; exit 2 }
$gale = "$env:APPDATA\com.kesomannen.gale\valheim\profiles\V3-3_Valheim Mods - Testbed"
if ($Fresh -and (Test-Path $save)) { Remove-Item $save -Recurse -Force }
if (Test-Path $prof) { Remove-Item $prof -Recurse -Force }
New-Item -ItemType Directory -Force "$prof\BepInEx\plugins\WildFauna", "$prof\BepInEx\config", $save | Out-Null
Copy-Item "$gale\BepInEx\core" "$prof\BepInEx\core" -Recurse
Copy-Item "$gale\BepInEx\plugins\ValheimModding-Jotunn" "$prof\BepInEx\plugins\ValheimModding-Jotunn" -Recurse
if (-not $NoMod) { Copy-Item "$root\bin\WildFauna.dll" "$prof\BepInEx\plugins\WildFauna\" }
@"
[1 - Spawning]
Enabled = false
SpawnChanceMultiplier = 0.37

[2 - Breeding]
LovePoints = 1
PregnancyMinutes = 0.5
GrowUpMinutes = 1.5
"@ | Set-Content "$prof\BepInEx\config\jj.valheim.wildfauna.cfg" -Encoding ascii
if (Test-Path $log) { Move-Item $log (Join-Path $tp ("server-" + (Get-Date -Format "HHmmss") + ".log")) -Force }

$args = @("--doorstop-enabled", "true", "--doorstop-target-assembly", "`"$prof\BepInEx\core\BepInEx.Preloader.dll`"",
          "-nographics", "-batchmode", "-name", "WFTest", "-port", "$Port", "-world", "wfsrv", "-password", $Password,
          "-public", "0", "-saveinterval", "60", "-savedir", "`"$save`"", "-logFile", "`"$log`"")
$p = Start-Process -FilePath $exe -ArgumentList $args -PassThru -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden
Set-Content $pidFile $p.Id
Write-Host "started own server PID $($p.Id), log $log"
$t0 = Get-Date
while (((Get-Date) - $t0).TotalSeconds -lt 300) {
    Start-Sleep -Seconds 3
    if ($p.HasExited) { Write-Host "server exited early (code $($p.ExitCode))" -ForegroundColor Red; exit 1 }
    if ((Test-Path $log) -and (Select-String -Path $log -Pattern "Game server connected" -Quiet)) {
        Write-Host ("server ready after {0:0} s" -f ((Get-Date) - $t0).TotalSeconds); exit 0
    }
}
Write-Host "server not ready after 300 s" -ForegroundColor Yellow
exit 3
