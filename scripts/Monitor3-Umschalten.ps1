<#
  Monitor3-Umschalten.ps1
  Schaltet den Eingang des AOC Q27G42XE (EDID-ID AOCB437) per DDC/CI um.

  Aufruf:
    .\Monitor3-Umschalten.ps1              # Standard: auf HDMI1 (Switch 2) umschalten
    .\Monitor3-Umschalten.ps1 -Ziel DP     # zurueck auf DisplayPort (PC)
    .\Monitor3-Umschalten.ps1 -Info        # nur aktuellen Eingangswert anzeigen, nichts umschalten

  Voraussetzung: DDC/CI im Monitor-Menue (OSD) eingeschaltet.
#>
param(
    [ValidateSet('HDMI1', 'HDMI2', 'DP')]
    [string]$Ziel = 'HDMI1',
    [switch]$Info,
    [string]$MonitorId = 'AOCB437'
)

# MCCS-Standardwerte fuer VCP-Code 0x60 (Input Source). Falls der Monitor anders reagiert:
# mit -Info den aktuellen Wert auslesen und hier anpassen.
$Eingaenge = @{ DP = 0x0F; HDMI1 = 0x11; HDMI2 = 0x12 }   # PC = DP, Switch 2 = HDMI1 (getestet)

if (-not ('MonDdc' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot '..\src\MonDdc.cs') }

$deviceName = $null
$hMon = [MonDdc]::Find($MonitorId, [ref]$deviceName)
if ($hMon -eq [IntPtr]::Zero) {
    Write-Host "Monitor $MonitorId nicht gefunden. Er ist vermutlich schon auf einem anderen Eingang." -ForegroundColor Yellow
    Write-Host "Zurueck auf DP: Monitor-Taste druecken und Eingang 'DisplayPort' waehlen."
    exit 1
}

try {
    $aktuell = [MonDdc]::Read($hMon, 0x60) -band 0xFF
    $aktuellName = ($Eingaenge.GetEnumerator() | Where-Object Value -eq $aktuell | Select-Object -First 1).Key
    Write-Host ("Gefunden: {0} ({1}), aktueller Eingang: 0x{2:X2} {3}" -f $MonitorId, $deviceName, $aktuell, $aktuellName)

    if ($Info) { exit 0 }

    $wert = $Eingaenge[$Ziel]
    if ($aktuell -eq $wert) { Write-Host "Schon auf $Ziel."; exit 0 }

    [MonDdc]::Write($hMon, 0x60, $wert)
    Write-Host ("Umgeschaltet auf {0} (0x{1:X2})." -f $Ziel, $wert) -ForegroundColor Green
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 2
}
