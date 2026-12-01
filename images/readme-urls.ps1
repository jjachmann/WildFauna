# Ersetzt im Paket-README Bildverweise images/<datei> durch die öffentlichen Links aus urls.json.
# Zeilen mit Bildern, für die es noch keinen Link gibt, werden entfernt (Hinweis im Build-Log).
param([Parameter(Mandatory)][string]$Readme, [Parameter(Mandatory)][string]$Map)
$ErrorActionPreference = "Stop"
$urls = @{}
if (Test-Path $Map) {
    $json = Get-Content $Map -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($p in $json.PSObject.Properties) { if ($p.Value) { $urls[$p.Name] = [string]$p.Value } }
}
$lines = Get-Content $Readme -Encoding UTF8
$out = New-Object System.Collections.Generic.List[string]
$missing = New-Object System.Collections.Generic.List[string]
foreach ($line in $lines) {
    $refs = [regex]::Matches($line, '\]\(images/([^)\s]+)\)')
    if ($refs.Count -eq 0) { $out.Add($line); continue }
    $ok = $true
    foreach ($m in $refs) {
        $f = $m.Groups[1].Value
        if ($urls.ContainsKey($f)) { $line = $line.Replace("](images/$f)", "]($($urls[$f]))") }
        else { $ok = $false; $missing.Add($f) }
    }
    if ($ok) { $out.Add($line) }
}
[System.IO.File]::WriteAllLines($Readme, $out, (New-Object System.Text.UTF8Encoding $false))
if ($missing.Count -gt 0) { Write-Host "README-Bilder ohne Link (im Paket weggelassen): $($missing -join ', ')" }
