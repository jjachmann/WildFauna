# Isolated in-game test of WildFauna (development only).
#   .\run-test.ps1 [-Mode all|photos|behaviour|death|family|trophy|temper|ice|soak|perf|join|rejoin|gallery|rig|parts] [-Only Fox,Beaver] [-TimeoutSec 900] [-KeepCache]
#   (-KeepCache keeps the generated-body cache of the previous run, to test a cached start)
# - Builds WildFauna + the test harness, assembles a throwaway BepInEx profile under $env:TEMP\wildfauna-test
#   (BepInEx core + Jotunn copied from the Testbed profile, nothing else), starts Valheim windowed with its own
#   -savedir (no access to the real characters/worlds), waits for the harness to quit the game.
# - Never starts if valheim.exe is already running; only ever stops the process it started itself (by PID).
param([string]$Mode = "all", [string]$Only = "", [int]$TimeoutSec = 900, [string]$Out = "", [switch]$KeepCache,
      [string]$Server = "127.0.0.1:2476", [string]$Password = "faunatest42", [switch]$NoMod, [int]$Days = 3, [switch]$FullTestbed)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
if (Get-Process valheim -ErrorAction SilentlyContinue) { Write-Host "valheim.exe is running - test not started." -ForegroundColor Yellow; exit 2 }

dotnet build "$root\WildFauna.csproj" -c Release -p:DeployToProfile=false -nologo -v:q "-clp:ErrorsOnly;NoSummary" | Out-Host
if ($LASTEXITCODE -ne 0) { throw "WildFauna build failed" }
dotnet build "$root\tools\TestHarness\TestHarness.csproj" -c Release -nologo -v:q "-clp:ErrorsOnly;NoSummary" | Out-Host
if ($LASTEXITCODE -ne 0) { throw "harness build failed" }

$gale = "$env:APPDATA\com.kesomannen.gale\valheim\profiles\V3-3_Valheim Mods - Testbed"
$tp = Join-Path $env:TEMP "wildfauna-test"
$prof = Join-Path $tp "profile"
$keep = Join-Path $tp "body-cache"
if ($KeepCache -and (Test-Path "$prof\BepInEx\cache\WildFauna")) { if (Test-Path $keep) { Remove-Item $keep -Recurse -Force }; Move-Item "$prof\BepInEx\cache\WildFauna" $keep }
if (Test-Path $prof) { Remove-Item $prof -Recurse -Force }
New-Item -ItemType Directory -Force "$prof\BepInEx\plugins\WildFauna" | Out-Null
if ($KeepCache -and (Test-Path $keep)) { New-Item -ItemType Directory -Force "$prof\BepInEx\cache" | Out-Null; Move-Item $keep "$prof\BepInEx\cache\WildFauna" }
Copy-Item "$gale\BepInEx\core" "$prof\BepInEx\core" -Recurse
Copy-Item "$gale\BepInEx\plugins\ValheimModding-Jotunn" "$prof\BepInEx\plugins\ValheimModding-Jotunn" -Recurse
if ($FullTestbed) {
    # -FullTestbed: every other mod of the Testbed profile comes along (copies; the profile itself is not touched),
    # to see WildFauna next to a full mod list
    Get-ChildItem "$gale\BepInEx\plugins" -Directory | Where-Object { $_.Name -notin @("ValheimModding-Jotunn", "WildFauna") } |
        ForEach-Object { Copy-Item $_.FullName "$prof\BepInEx\plugins\$($_.Name)" -Recurse }
    foreach ($sub in "patchers", "config") { if (Test-Path "$gale\BepInEx\$sub") { Copy-Item "$gale\BepInEx\$sub" "$prof\BepInEx\$sub" -Recurse } }
    Remove-Item "$prof\BepInEx\config\jj.valheim.wildfauna.cfg" -ErrorAction SilentlyContinue
}
if (-not $NoMod) { Copy-Item "$root\bin\WildFauna.dll" "$prof\BepInEx\plugins\WildFauna\" }   # -NoMod: a client without the mod (must be turned away)
Copy-Item "$root\tools\TestHarness\bin\WildFaunaTest.dll" "$prof\BepInEx\plugins\WildFauna\"
$save = Join-Path $tp "save"
New-Item -ItemType Directory -Force $save | Out-Null
if ($Out -eq "") { $Out = Join-Path $tp ("out-" + (Get-Date -Format "HHmmss")) }
New-Item -ItemType Directory -Force $Out | Out-Null

$env:WF_TEST_OUT = $Out
$env:WF_TEST_MODE = $Mode
$env:WF_TEST_ONLY = $Only
$env:WF_TEST_SERVER = $Server
$env:WF_TEST_DAYS = "$Days"   # -Mode soak: days to stay in each biome
$env:WF_TEST_EXPECT_REJECT = if ($NoMod) { "1" } else { "" }
$exe = "C:\Program Files (x86)\Steam\steamapps\common\Valheim\valheim.exe"
$args = @("--doorstop-enabled", "true", "--doorstop-target-assembly", "`"$prof\BepInEx\core\BepInEx.Preloader.dll`"",
          "-savedir", "`"$save`"", "-screen-width", "1280", "-screen-height", "720", "-screen-fullscreen", "0")
if ($Mode -eq "join" -or $Mode -eq "rejoin") { $args += @("-password", $Password) }   # client of server-test.ps1
$p = Start-Process -FilePath $exe -ArgumentList $args -PassThru -WorkingDirectory (Split-Path $exe)
Write-Host "Started valheim PID $($p.Id), output $Out"
if (-not $p.WaitForExit($TimeoutSec * 1000)) {
    Write-Host "Timeout - stopping own instance PID $($p.Id)" -ForegroundColor Yellow
    Stop-Process -Id $p.Id -Force
}
Copy-Item "$prof\BepInEx\LogOutput.log" "$Out\LogOutput.log" -ErrorAction SilentlyContinue
Write-Host "Done. Output: $Out"
