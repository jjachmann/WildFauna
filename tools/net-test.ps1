# The whole multiplayer check in one go (development only; uses server-test.ps1 and run-test.ps1):
#   own dedicated server -> a client plays the behaviour test on it -> the server saves, stops and starts again ->
#   the client comes back and counts what is left -> a client without the mod must be turned away.
# While no player is there, the animals at the start temple are run by the server itself (it owns what lies around
# the world's origin), so the rejoin also shows that the mod's logic works on the headless process.
param([switch]$SkipNoMod)
$ErrorActionPreference = "Stop"
$here = $PSScriptRoot
$tp = Join-Path $env:TEMP "wildfauna-test"
$log = Join-Path $tp "server.log"
function Last-Out { Get-ChildItem $tp -Directory -Filter "out-*" | Sort-Object LastWriteTime | Select-Object -Last 1 }
function Show([string]$pattern) {
    $d = Last-Out
    Select-String -Path "$($d.FullName)\report.txt" -Pattern $pattern | ForEach-Object { $l = $_.Line -replace '^\[[^\]]*\] ', ''; $l.Substring(0, [Math]::Min(300, $l.Length)) }
    "client errors: " + (Select-String -Path "$($d.FullName)\LogOutput.log" -Pattern "^\[(Error|Fatal)").Count
}

& "$here\server-test.ps1" -Action start -Fresh
if ($LASTEXITCODE -ne 0) { throw "server did not start" }
try {
    & "$here\run-test.ps1" -Mode join -TimeoutSec 560 | Out-Null
    Show "NET |RESULT|JOIN"
    # wait for a world save after the client has left, so the restart loads what the client did
    $t0 = Get-Date
    do {
        Start-Sleep 5
        $save = Select-String -Path $log -Pattern "World save \(5/5\)" | Select-Object -Last 1
        $disc = Select-String -Path $log -Pattern "RPC_Disconnect" | Select-Object -Last 1
    } while ((-not $save -or -not $disc -or $save.LineNumber -lt $disc.LineNumber) -and ((Get-Date) - $t0).TotalSeconds -lt 180)
    Start-Sleep 45      # the server runs the animals on its own for a while
    "server errors before restart: " + (Select-String -Path $log, "$tp\server-profile\BepInEx\LogOutput.log" -Pattern "Exception|^\[(Error|Fatal)").Count
    & "$here\server-test.ps1" -Action stop
    & "$here\server-test.ps1" -Action start
    if ($LASTEXITCODE -ne 0) { throw "server did not start again" }
    Start-Sleep 60      # ... and again after the restart, before anybody joins
    & "$here\run-test.ps1" -Mode rejoin -TimeoutSec 300 | Out-Null
    Show "NET (ok|FAIL|before|after)|JOIN"
    if (-not $SkipNoMod) {
        & "$here\run-test.ps1" -Mode join -NoMod -TimeoutSec 240 | Out-Null
        Show "JOIN"
        Select-String -Path "$tp\server-profile\BepInEx\LogOutput.log" -Pattern "Missing mod on client|Disconnecting modded client" | Select-Object -First 2 | ForEach-Object { $_.Line }
    }
    "server errors after restart: " + (Select-String -Path $log, "$tp\server-profile\BepInEx\LogOutput.log" -Pattern "Exception|^\[(Error|Fatal)").Count
}
finally { & "$here\server-test.ps1" -Action stop }
