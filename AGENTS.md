# AGENTS.md – DisplaySwitcher

Anleitung für Coding-Agents (Claude Code, Codex usw.), die in diesem Repo arbeiten.

## Zweck

Werkzeug zum schnellen Verwalten des **dritten Monitors** am Windows-PC. Dieser Monitor hängt
an zwei Quellen:

- **DisplayPort (DP)**: der PC
- **HDMI1**: eine Nintendo Switch 2

Hauptfunktion: den Eingang per Software umschalten, ohne die OSD-Tasten am Monitor zu benutzen.
Weitere Funktionen (siehe „Ausbauideen“) sollen dazukommen.

## Hardware

| Eigenschaft     | Wert                                     |
|-----------------|------------------------------------------|
| Monitor         | AOC Q27G42XE                             |
| EDID-ID         | `AOCB437` (steckt in der Display-Device-ID) |
| Protokoll       | DDC/CI, VCP-Code `0x60` (Input Source)   |
| Eingangswerte   | `DP = 0x0F` (PC), `HDMI1 = 0x11` (Switch 2), `HDMI2 = 0x12` (frei) |
| Voraussetzung   | DDC/CI im Monitor-OSD eingeschaltet      |

Capabilities von Monitor 3 (gelesen 2026-12-05): `60(0F 11 12)` für Eingänge, außerdem
`10` Helligkeit, `12` Kontrast, `62` Lautstärke, `D6(01 04 05)` Power, `DC` Bildmodus.

**Getestet am 2026-12-05 mit `scripts/Monitor-Interaktiv.ps1`:** Wechsel zwischen `0x0F` (DP, PC) und
`0x11` (HDMI1, Switch 2) funktioniert in beide Richtungen per DDC/CI. Windows behält den Monitor
auch auf HDMI1, daher klappt das Zurückschalten auf DP per Skript.

Weitere Monitore am PC: zwei AOC 27G1G4 (EDID `AOC2701`, gleiche ID). Unterscheidung nur über
den Device-Namen (`\\.\DISPLAY1`, `\\.\DISPLAY2`), nicht über die EDID-ID.

## Struktur

```
DisplaySwitcher.slnx
nuget.config                  # Paketquelle nuget.org (die globale NuGet-Konfiguration hat keine)
src/MonDdc.cs                 # DDC/CI-Klasse, gemeinsam fuer App und Skripte
src/DisplaySwitcher/          # WinForms-App (.NET 10)
  Core/                       # testbare Logik, ohne Hardware und ohne UI
  Platform/                   # echte Hardware (DdcMonitorControl) und Registry (RegistryRunKey)
  Ui/                         # MainForm, AppIcon (laedt das eingebettete Icon)
  Assets/DisplaySwitcher.ico  # App-Icon, erzeugt von tools/New-AppIcon.ps1
tests/DisplaySwitcher.Tests/  # xUnit
scripts/                      # PowerShell-Skripte und .cmd-Starter (Fallback)
tools/New-AppIcon.ps1         # zeichnet das Icon neu (Monitor + Wechselpfeile), plus Vorschau-PNG
tools/Scan-Vcp.ps1            # liest alle VCP-Codes (nur lesen) und vergleicht zwei Scans
docs/superpowers/             # Design und Plan
```

### App (`src/DisplaySwitcher`)

- Fenster mit zwei Tabs: **Umschalten** (ein Knopf pro Quelle, aktueller Eingang) und
  **Einstellungen** (Monitor, Quellen-Tabelle: Name + Anschluss aus Liste, z. B. „HDMI 1“, „Beim Schließen in den Infobereich“,
  „Mit Windows starten“).
- Icon im Infobereich: Doppelklick öffnet, Rechtsklick schaltet um oder beendet.
- Tab **Info**: Version (`<Version>` im csproj, plus Git-Commit), Build-Zeitpunkt (AssemblyMetadata
  `BuildTimestamp`), Exe-Pfad, Link zum Repository. Version bei Releases im csproj erhöhen.
- Nach jedem Umschalten liest `SwitchService.VerifyAsync` den Eingang 10 s lang alle 0,5 s nach
  (ohne erneut umzuschalten). Springt der Monitor zurück, weil die Quelle kein Signal liefert
  (z. B. Switch 2 im Standby), meldet die App das (Statuszeile, bei verstecktem Fenster Sprechblase).
- Einstellungen: `%APPDATA%\DisplaySwitcher\settings.json`. Kaputte Datei → Standardwerte.
- Autostart: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, Wert `DisplaySwitcher`, Argument `--tray`.
- Nur eine Instanz (Mutex `Local\DisplaySwitcher.SingleInstance`).
- Hardware nur über `IMonitorControl`, Registry nur über `IRunKey`. Logik in `Core/` kennt weder
  WinForms noch `MonDdc`.

Befehle (im Repo-Root):

```
dotnet build DisplaySwitcher.slnx
dotnet test DisplaySwitcher.slnx
```

`publish.cmd` (Doppelklick) erzeugt die feste Kopie für den Alltag: `dist\DisplaySwitcher.exe`,
eine einzelne Exe (Single-File, framework-abhängig, ca. 700 KB). Bricht ab, wenn die App läuft.
Der Autostart sollte auf diese Exe zeigen, nicht auf die Debug-Exe. `dist/` ist ignoriert.

Die Exe braucht die .NET 10 Desktop Runtime. Läuft die App, schlägt `build` wegen gesperrter
Exe fehl: vorher über das Tray-Menü beenden.

### `src/MonDdc.cs`

Gemeinsame C#-Klasse (P/Invoke auf `user32.dll` und `dxva2.dll`). Die App bindet sie als Link ein,
die Skripte laden sie mit `Add-Type -Path (Join-Path $PSScriptRoot '..\src\MonDdc.cs')`.
**Muss C# 5 und ASCII bleiben** (Compiler von PowerShell 5.1). Ihre Nullable-Warnungen sind
per `.editorconfig` nur für diese Datei abgeschaltet (kein `#nullable` möglich).

- `MonDdc.List()` liefert alle aktiven Monitore als `MonInfo` (Nr, HMonitor, DeviceName, EdidId, Größe, Primary).
- `MonDdc.Find(edidId, out deviceName)` sucht das `HMONITOR` zu einer EDID-ID.
- `MonDdc.Read` / `MonDdc.Write` lesen bzw. schreiben einen VCP-Wert.
- `MonDdc.Capabilities` liest den MCCS-Capabilities-String (dauert ca. 1–2 s).

### Skripte (`scripts/`)

- `Monitor-Interaktiv.ps1` + `Interaktiv.cmd`: Testmenü in einer Schleife. Monitor wählen,
  dann Eingang wählen (Standardliste, Werte aus den Capabilities oder eigener Hex-Wert).
  Findet den Monitor nach jedem Schritt neu; ist er weg, geht es zurück zur Monitorliste.
- `Monitor3-Umschalten.ps1`: Schnell-Umschalter für Monitor 3.
  - Parameter: `-Ziel HDMI1|HDMI2|DP` (Standard `HDMI1`), `-Info` (nur lesen),
    `-MonitorId` (Standard `AOCB437`).
  - Exit-Codes: `0` = OK bzw. schon auf Ziel, `1` = Monitor nicht gefunden, `2` = DDC-Fehler.
- `Switch2.cmd`: Doppelklick-Starter, schaltet auf HDMI1 (Switch 2) und schließt nach 3 Sekunden.
- `DP.cmd`: Doppelklick-Starter, schaltet zurück auf DP, wartet mit `pause` auf eine Taste.

## Monitor-Einstellung: Eingangswahl muss auf Auto stehen

- **Auto-Eingang (Werkseinstellung):** Zurückschalten auf DP per DDC/CI funktioniert (getestet
  2026-12-05). Nachteil: Liefert die neue Quelle kein Signal (Switch 2 im Standby), springt der
  Monitor nach einigen Sekunden von selbst zurück. Die App erkennt das (`SwitchService.VerifyAsync`).
- **Fester Eingang:** Ist HDMI aktiv, antwortet der Monitor über DP nicht mehr auf DDC/CI
  („VCP lesen fehlgeschlagen“), Schreiben wird ignoriert. Zurück nur per OSD-Taste.
  Vom Benutzer am 2026-12-05 beobachtet. Nicht verwenden.
- Die Eingangswahl Auto/fest ist **nicht per DDC/CI schaltbar**: Scan aller 256 VCP-Codes vor und
  nach dem Umstellen im OSD ergab keinen Unterschied (2026-12-05, `tools/Scan-Vcp.ps1`). Die drei-Byte-
  Codes aus den Capabilities (`E2A0xx`, `F8E1xx`) sind über `dxva2` nicht erreichbar.

## Konventionen

- Zielplattform: Windows 11. App: .NET 10 (`net10.0-windows`), WinForms. Skripte:
  **Windows PowerShell 5.1** (`powershell.exe`), kein PowerShell-7-only-Code.
- Abhängigkeiten klein halten. App: nur `System.Management` (WMI-Modellnamen); Tests: xUnit.
  Kein ControlMyMonitor o. Ä.
- Texte auf Deutsch. App-Code (UTF-8) darf Umlaute enthalten. In `.ps1`/`.cmd` und
  `src/MonDdc.cs` **keine Umlaute** (`ae`, `oe`, `ue`, `ss`): PowerShell 5.1 liest Dateien ohne BOM als ANSI.
- `.cmd`-Starter rufen das Skript immer mit `-NoProfile -ExecutionPolicy Bypass -File "%~dp0..."` auf.
- Neue DDC-Funktionen in `MonDdc.cs` ergänzen, nicht duplizieren.
- Neue Logik in `Core/` mit Tests (Test zuerst). UI und `Platform/` bleiben dünn.

## Testen

1. `dotnet test DisplaySwitcher.slnx`: Logik (Einstellungen, Hex-Werte, Monitor-Zuordnung,
   Umschalten mit Fake-Hardware, Autostart mit Fake-Registry).
2. Hardware gefahrlos prüfen: `scripts\Monitor3-Umschalten.ps1 -Info` (liest nur).
3. Umschalten nur testen, wenn der Benutzer zustimmt. Der Agent sieht den Monitor nicht.
4. UI wird von Hand getestet.

## Ausbauideen

- Globaler Hotkey (Toggle PC/Switch 2).
- (Verworfen 2026-12-05: Regler für Helligkeit, Lautstärke usw. – dafür nutzt der Benutzer AOC G-Menu.)
- Profile je Quelle (z. B. Switch 2: andere Helligkeit, Lautstärke).
- Windows-Anzeigekonfiguration mitschalten (Monitor 3 deaktivieren/aktivieren, Fenster verschieben).
