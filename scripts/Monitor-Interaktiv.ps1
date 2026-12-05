<#
  Monitor-Interaktiv.ps1
  Interaktives Testwerkzeug: Monitor auswaehlen, Eingang (VCP 0x60) lesen und umschalten.
  Laeuft in einer Schleife, damit man wiederholt testen kann.

  Aufruf:
    .\Monitor-Interaktiv.ps1        # oder Doppelklick auf Interaktiv.cmd

  Voraussetzung: DDC/CI im Monitor-Menue (OSD) eingeschaltet.
#>

$ErrorActionPreference = 'Stop'
if (-not ('MonDdc' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot '..\src\MonDdc.cs') }

# MCCS-Standardwerte fuer VCP 0x60 (Input Source). Hersteller weichen teils ab:
# im Zweifel im Menue "Capabilities lesen" waehlen.
$EingangNamen = @{
    0x01 = 'VGA1'; 0x02 = 'VGA2'; 0x03 = 'DVI1'; 0x04 = 'DVI2'
    0x0F = 'DP1';  0x10 = 'DP2';  0x11 = 'HDMI1'; 0x12 = 'HDMI2'; 0x1B = 'USB-C'
}
# Werte, die ohne Capabilities angeboten werden.
$StandardWerte = @(0x0F, 0x10, 0x11, 0x12, 0x1B)

function Get-EingangName([int]$Wert) {
    if ($EingangNamen.ContainsKey($Wert)) { $EingangNamen[$Wert] } else { '?' }
}

function Format-Eingang($Wert) {
    if ($null -eq $Wert) { 'DDC/CI antwortet nicht' } else { '0x{0:X2} {1}' -f $Wert, (Get-EingangName $Wert) }
}

# Modellnamen aus der EDID (WMI), Schluessel = EDID-ID wie "AOCB437".
function Get-ModellNamen {
    $namen = @{}
    try {
        Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorID -ErrorAction Stop | ForEach-Object {
            $edid = ($_.InstanceName -split '\\')[1]
            $name = -join ($_.UserFriendlyName | Where-Object { $_ -ne 0 } | ForEach-Object { [char]$_ })
            if ($edid -and $name) { $namen[$edid] = $name }
        }
    } catch { }
    $namen
}

function Get-Modell($Monitor) {
    if ($Monitor.EdidId -and $Modelle.ContainsKey($Monitor.EdidId)) { $Modelle[$Monitor.EdidId] } else { '' }
}

# Aktueller Eingang oder $null, wenn der Monitor nicht ueber DDC/CI antwortet.
function Read-Eingang([IntPtr]$HMonitor) {
    try { [int]([MonDdc]::Read($HMonitor, 0x60) -band 0xFF) } catch { $null }
}

# Monitor in der aktuellen Liste wiederfinden (HMONITOR kann sich nach Umschalten aendern).
function Find-Monitor($Monitor) {
    [MonDdc]::List() | Where-Object { $_.DeviceName -eq $Monitor.DeviceName -and $_.EdidId -eq $Monitor.EdidId } |
        Select-Object -First 1
}

function ConvertFrom-Hex([string]$Text) {
    $t = $Text.Trim() -replace '^0[xX]', ''
    [int]$v = 0
    if ([int]::TryParse($t, [Globalization.NumberStyles]::HexNumber, $null, [ref]$v) -and $v -ge 0 -and $v -le 0xFF) { return $v }
    $null
}

function Show-Monitore($Liste) {
    Write-Host ''
    Write-Host '=== Monitore ===' -ForegroundColor Cyan
    foreach ($m in $Liste) {
        $primaer = if ($m.Primary) { ' (primaer)' } else { '' }
        Write-Host ('  [{0}] {1,-14} {2,-8} {3,-14} {4}x{5} @ {6},{7}{8}' -f `
            $m.Nr, $m.DeviceName, $m.EdidId, (Get-Modell $m), $m.Width, $m.Height, $m.Left, $m.Top, $primaer)
        Write-Host ('      Eingang: {0}' -f (Format-Eingang (Read-Eingang $m.HMonitor))) -ForegroundColor DarkGray
    }
}

function Invoke-MonitorMenue($Monitor) {
    $werte = $StandardWerte
    $quelle = 'Standardliste'

    while ($true) {
        $m = Find-Monitor $Monitor
        if (-not $m) {
            Write-Host ''
            Write-Host "Monitor $($Monitor.DeviceName) ($($Monitor.EdidId)) ist nicht mehr sichtbar." -ForegroundColor Yellow
            Write-Host 'Vermutlich auf einen Eingang ohne PC-Signal gewechselt. Zurueck nur per OSD-Taste am Monitor.'
            return
        }

        $aktuell = Read-Eingang $m.HMonitor
        Write-Host ''
        Write-Host ('=== [{0}] {1} {2} {3} ===' -f $m.Nr, $m.DeviceName, $m.EdidId, (Get-Modell $m)) -ForegroundColor Cyan
        Write-Host ('Aktueller Eingang: {0}' -f (Format-Eingang $aktuell))
        Write-Host "Eingaenge ($quelle):"
        for ($i = 0; $i -lt $werte.Count; $i++) {
            $marker = if ($werte[$i] -eq $aktuell) { '*' } else { ' ' }
            Write-Host ('  [{0}]{1} 0x{2:X2} {3}' -f ($i + 1), $marker, $werte[$i], (Get-EingangName $werte[$i]))
        }
        Write-Host '  [c] Capabilities lesen   [x] eigener Hex-Wert   [r] neu lesen   [b] zurueck'

        $eingabe = (Read-Host 'Auswahl').Trim()
        $ziel = $null
        [int]$n = 0

        if ($eingabe -eq 'b') { return }
        elseif ($eingabe -eq 'r' -or $eingabe -eq '') { continue }
        elseif ($eingabe -eq 'c') {
            try {
                Write-Host 'Lese Capabilities ...' -ForegroundColor DarkGray
                $caps = [MonDdc]::Capabilities($m.HMonitor)
                Write-Host $caps -ForegroundColor DarkGray
                if ($caps -match '(?i)\b60\s*\(\s*([0-9A-F ]+?)\s*\)') {
                    $werte = @($Matches[1] -split '\s+' | ForEach-Object { [Convert]::ToInt32($_, 16) })
                    $quelle = 'laut Capabilities'
                } else {
                    Write-Host 'Keine Werteliste fuer VCP 0x60 im Capabilities-String.' -ForegroundColor Yellow
                }
            } catch {
                Write-Host $_.Exception.Message -ForegroundColor Red
            }
            continue
        }
        elseif ($eingabe -eq 'x') {
            $ziel = ConvertFrom-Hex (Read-Host 'Hex-Wert (00-FF, z. B. 12)')
            if ($null -eq $ziel) { Write-Host 'Ungueltiger Hex-Wert.' -ForegroundColor Yellow; continue }
        }
        elseif ([int]::TryParse($eingabe, [ref]$n) -and $n -ge 1 -and $n -le $werte.Count) {
            $ziel = $werte[$n - 1]
        }
        else {
            Write-Host 'Ungueltige Auswahl.' -ForegroundColor Yellow
            continue
        }

        try {
            [MonDdc]::Write($m.HMonitor, 0x60, [uint32]$ziel)
            Write-Host ('Gesendet: 0x{0:X2} {1}. Warte 3 s ...' -f $ziel, (Get-EingangName $ziel)) -ForegroundColor Green
            Start-Sleep -Seconds 3
        } catch {
            Write-Host $_.Exception.Message -ForegroundColor Red
        }
    }
}

$Modelle = Get-ModellNamen

while ($true) {
    $liste = @([MonDdc]::List())
    Show-Monitore $liste

    $eingabe = (Read-Host 'Monitor-Nr waehlen (Enter = neu laden, q = Ende)').Trim()
    if ($eingabe -eq 'q') { break }
    if ($eingabe -eq '') { continue }

    [int]$n = 0
    $auswahl = $null
    if ([int]::TryParse($eingabe, [ref]$n)) { $auswahl = $liste | Where-Object { $_.Nr -eq $n } | Select-Object -First 1 }
    if (-not $auswahl) { Write-Host 'Ungueltige Nummer.' -ForegroundColor Yellow; continue }

    Invoke-MonitorMenue $auswahl
}
