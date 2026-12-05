<#
  Scan-Vcp.ps1
  Liest alle VCP-Codes 0x00-0xFF eines Monitors (nur lesen, schreibt nichts) und speichert sie als CSV.
  Zweck: herstellerspezifische Codes finden. Zweimal laufen lassen (vorher/nachher eine OSD-Einstellung
  aendern) und mit -Compare vergleichen.

  Aufruf (aus dem Repo-Root):
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Scan-Vcp.ps1 -Out scan-a.csv
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Scan-Vcp.ps1 -Out scan-b.csv
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\Scan-Vcp.ps1 -Compare scan-a.csv, scan-b.csv
#>
param(
    [string]$MonitorId = 'AOCB437',
    [string]$Out,
    [string[]]$Compare
)

$ErrorActionPreference = 'Stop'

if ($Compare) {
    # Mit -File kommt "a.csv,b.csv" als ein String an.
    $Compare = @($Compare | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    $a = @{}; Import-Csv $Compare[0] | ForEach-Object { $a[$_.Code] = $_.Value }
    $b = @{}; Import-Csv $Compare[1] | ForEach-Object { $b[$_.Code] = $_.Value }
    $codes = @($a.Keys) + @($b.Keys) | Sort-Object -Unique
    $diff = foreach ($c in $codes) {
        if ($a[$c] -ne $b[$c]) { [pscustomobject]@{ Code = $c; Vorher = $a[$c]; Nachher = $b[$c] } }
    }
    if ($diff) { $diff | Format-Table -AutoSize } else { Write-Host 'Keine Unterschiede.' }
    exit 0
}

if (-not ('MonDdc' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot '..\src\MonDdc.cs') }

$deviceName = $null
$hMon = [MonDdc]::Find($MonitorId, [ref]$deviceName)
if ($hMon -eq [IntPtr]::Zero) { Write-Host "Monitor $MonitorId nicht gefunden." -ForegroundColor Yellow; exit 1 }

$rows = for ($code = 0; $code -le 0xFF; $code++) {
    try {
        $v = [MonDdc]::Read($hMon, [byte]$code)
        [pscustomobject]@{ Code = ('0x{0:X2}' -f $code); Value = ('0x{0:X4}' -f $v) }
    } catch { }
}

Write-Host ("{0}: {1} lesbare Codes" -f $deviceName, @($rows).Count)
if ($Out) { $rows | Export-Csv -NoTypeInformation -Path $Out; Write-Host "Gespeichert: $Out" }
else { $rows | Format-Table -AutoSize }
