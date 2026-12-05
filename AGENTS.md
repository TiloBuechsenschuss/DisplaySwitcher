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

**Getestet am 2026-12-05 mit `Monitor-Interaktiv.ps1`:** Wechsel zwischen `0x0F` (DP, PC) und
`0x11` (HDMI1, Switch 2) funktioniert in beide Richtungen per DDC/CI. Windows behält den Monitor
auch auf HDMI1, daher klappt das Zurückschalten auf DP per Skript.

Weitere Monitore am PC: zwei AOC 27G1G4 (EDID `AOC2701`, gleiche ID). Unterscheidung nur über
den Device-Namen (`\\.\DISPLAY1`, `\\.\DISPLAY2`), nicht über die EDID-ID.

## Dateien

- `MonDdc.cs`: gemeinsame C#-Klasse (P/Invoke auf `user32.dll` und `dxva2.dll`). Skripte laden
  sie mit `Add-Type -Path (Join-Path $PSScriptRoot 'MonDdc.cs')`. Muss mit dem C#-5-Compiler
  von PowerShell 5.1 kompilieren.
  - `MonDdc.List()` liefert alle aktiven Monitore als `MonInfo` (Nr, HMonitor, DeviceName, EdidId, Größe, Primary).
  - `MonDdc.Find(edidId, out deviceName)` sucht das `HMONITOR` zu einer EDID-ID.
  - `MonDdc.Read` / `MonDdc.Write` lesen bzw. schreiben einen VCP-Wert.
  - `MonDdc.Capabilities` liest den MCCS-Capabilities-String (dauert ca. 1–2 s).
- `Monitor-Interaktiv.ps1` + `Interaktiv.cmd`: Testmenü in einer Schleife. Monitor wählen,
  dann Eingang wählen (Standardliste, Werte aus den Capabilities oder eigener Hex-Wert).
  Findet den Monitor nach jedem Schritt neu; ist er weg, geht es zurück zur Monitorliste.
- `Monitor3-Umschalten.ps1`: Schnell-Umschalter für Monitor 3.
  - Parameter: `-Ziel HDMI1|HDMI2|DP` (Standard `HDMI1`), `-Info` (nur lesen),
    `-MonitorId` (Standard `AOCB437`).
  - Exit-Codes: `0` = OK bzw. schon auf Ziel, `1` = Monitor nicht gefunden, `2` = DDC-Fehler.
- `Switch2.cmd`: Doppelklick-Starter, schaltet auf HDMI1 (Switch 2) und schließt nach 3 Sekunden.
- `DP.cmd`: Doppelklick-Starter, schaltet zurück auf DP, wartet mit `pause` auf eine Taste
  (damit Fehlermeldungen lesbar bleiben).

## Hinweis zum Verlust des Monitors

Ursprüngliche Annahme: Nach dem Wechsel weg von DP verliert Windows den Monitor, und
Zurückschalten geht nur per OSD-Taste. Der Test vom 2026-12-05 widerlegt das für DP und HDMI1.
Falls `MonDdc.Find` den Monitor doch einmal nicht findet (Exit-Code `1`), bleibt die
OSD-Taste der Rückweg.

## Konventionen

- Zielplattform: Windows 11, **Windows PowerShell 5.1** (`powershell.exe`). Kein PowerShell-7-only-Code.
- Keine externen Abhängigkeiten (kein ControlMyMonitor, keine Module). Native Aufrufe über `Add-Type`.
- Benutzermeldungen und Kommentare auf Deutsch, **ohne Umlaute** in `.ps1`/`.cmd`
  (`ae`, `oe`, `ue`, `ss`). Grund: PowerShell 5.1 liest Dateien ohne BOM als ANSI.
- `.cmd`-Starter rufen das Skript immer mit `-NoProfile -ExecutionPolicy Bypass -File "%~dp0..."` auf.
- Eingangswerte nur in der Tabelle `$Eingaenge` pflegen, nicht im Code verstreuen.
- Neue Funktionen als Parameter oder als eigenes Skript ergänzen. Neue DDC-Funktionen in
  `MonDdc.cs` ergänzen, nicht in einzelnen Skripten duplizieren.

## Testen

Es gibt keine automatischen Tests. Jede Änderung wirkt auf echte Hardware.

1. Gefahrlos prüfen: `.\Monitor3-Umschalten.ps1 -Info` (liest nur den aktuellen Eingang).
2. Umschalten nur testen, wenn der Benutzer zustimmt. Der Agent sieht den Monitor nicht und
   sieht nicht, was auf dem Bildschirm passiert.
3. Exit-Codes nach Änderungen prüfen (`$LASTEXITCODE`).

## Ausbauideen

- Globaler Hotkey oder Tray-Icon für schnelles Umschalten (Toggle DP/HDMI1).
- Weitere VCP-Codes: Helligkeit (`0x10`), Kontrast (`0x12`), Lautstärke (`0x62`), Power (`0xD6`).
- Profile je Quelle (z. B. Switch 2: andere Helligkeit, Lautstärke).
- Windows-Anzeigekonfiguration mitschalten (Monitor 3 deaktivieren/aktivieren, Fenster verschieben).
