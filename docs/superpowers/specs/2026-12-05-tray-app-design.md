# DisplaySwitcher Tray-App (MVP) – Design

Stand: 2026-12-05, vom Benutzer im Chat freigegeben (inkl. Wechsel auf .NET 10 + xUnit).

## Ziel

Eine kleine Windows-`.exe` ersetzt die `.cmd`-Doppelklicks für das Umschalten von Monitor 3
(AOC Q27G42XE) zwischen PC (DP, `0x0F`) und Switch 2 (HDMI1, `0x11`).

- Kleines Fenster mit zwei Tabs: **Umschalten** und **Einstellungen**.
- Einstellungen bleiben über Neustarts erhalten.
- Minimiert in den Infobereich (Notification Area).
- Logik mit automatischen Tests abgesichert.

Nicht-Ziele im MVP: Helligkeit/Lautstärke, Hotkeys, Profile, Installer, eigenes Exe-Icon,
UI-Tests, Tests gegen echte Hardware.

## Ansätze

1. C# WinForms mit `csc.exe` aus .NET Framework 4.x: keine Installation, aber C# 5 und kein
   brauchbares Test-Framework. Verworfen, weil der Benutzer Tests will.
2. **C# WinForms auf .NET 10 (LTS) + xUnit** (gewählt). Benutzer installiert das .NET 10 SDK.
   Modernes C#, `dotnet test`. Exe braucht die .NET 10 Desktop Runtime (kommt mit dem SDK).
3. PowerShell-GUI: kein echtes Exe, schlecht testbar.

## Design

- **Umschalten-Tab:** Monitor und aktueller Eingang; ein großer Knopf pro Quelle; Knopf „Neu lesen“;
  Statuszeile für Fehler.
- **Einstellungen-Tab:**
  - Monitor-Auswahl (Liste aller Monitore: Device-Name, EDID-ID, Modell aus WMI).
  - Quellen-Tabelle: Name + Hex-Wert. Standard: `PC = 0F`, `Switch 2 = 11`.
  - Checkbox „Beim Schließen in den Infobereich“ (Standard an).
  - Checkbox „Mit Windows starten“ (Registry `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`,
    Wert `DisplaySwitcher`, startet mit `--tray`).
  - Knopf „Speichern“.
- **Infobereich-Icon:** Doppelklick öffnet das Fenster. Rechtsklick-Menü: eine Zeile pro Quelle
  (aktuelle mit Haken), „Öffnen“, „Beenden“.
- **Persistenz:** `%APPDATA%\DisplaySwitcher\settings.json` (System.Text.Json).
- **Monitor-Zuordnung:** gespeichert werden EDID-ID und Device-Name. Treffer auf beides zuerst,
  sonst erster Treffer auf die EDID-ID. Nötig, weil zwei 27G1G4 dieselbe EDID-ID haben.
- **Eine Instanz:** benannter Mutex; eine zweite Instanz beendet sich sofort.
- **Testbarkeit:** Hardware-Zugriff hinter `IMonitorControl`, Registry hinter `IRunKey`.
  Die Logik wird mit Fakes getestet.

## Struktur

- `DisplaySwitcher.sln`
- `src/MonDdc.cs`: gemeinsam mit den PowerShell-Skripten, bleibt C#-5-kompatibel und ASCII.
- `src/DisplaySwitcher/`: WinForms-App, bindet `..\MonDdc.cs` als Link ein.
- `tests/DisplaySwitcher.Tests/`: xUnit.
- `scripts/`: bisherige `.ps1`/`.cmd`, laden `..\src\MonDdc.cs`.

## Dem Umsetzer überlassen

Layout-Details, Tray-Icon (zur Laufzeit gezeichnet), Wortlaut der Fehlermeldungen.
