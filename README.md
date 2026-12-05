# DisplaySwitcher

Kleine Windows-App, die den Eingang eines Monitors per DDC/CI umschaltet, zum Beispiel zwischen
PC (DisplayPort) und Spielkonsole (HDMI), ohne die Tasten am Monitor zu benutzen.

- Fenster mit zwei Tabs: **Umschalten** (ein Knopf pro Quelle) und **Einstellungen**.
- Läuft im Infobereich der Taskleiste. Rechtsklick auf das Icon schaltet direkt um.
- Einstellungen bleiben gespeichert, optional Start mit Windows.

## Voraussetzungen

- Windows 10 oder 11
- Monitor mit **DDC/CI**, im Monitor-Menü (OSD) eingeschaltet
- Zum Bauen: [.NET 10 SDK](https://dotnet.microsoft.com/download)

  ```powershell
  winget install Microsoft.DotNet.SDK.10
  ```

- Zum Ausführen: .NET 10 Desktop Runtime (ist im SDK enthalten)

## Bauen

Im Repo-Ordner:

```powershell
dotnet build DisplaySwitcher.slnx
```

Die Exe liegt danach unter `src\DisplaySwitcher\bin\Debug\net10.0-windows\DisplaySwitcher.exe`.

## Testen

```powershell
dotnet test DisplaySwitcher.slnx
```

Die Tests prüfen die Logik (Einstellungen, Monitor-Zuordnung, Umschalten, Autostart) mit
nachgebauter Hardware. Der Monitor wird dabei nicht angesprochen.

## Feste Version erzeugen

`publish.cmd` per Doppelklick starten, oder:

```powershell
.\publish.cmd
```

Ergebnis: `dist\DisplaySwitcher.exe`, eine einzelne Exe für den Alltag. Diese Version sollte für
„Mit Windows starten“ verwendet werden, damit Entwickler-Builds sie nicht sperren.
Das Skript bricht ab, solange DisplaySwitcher läuft: vorher über das Tray-Menü beenden.

## Benutzung

1. `DisplaySwitcher.exe` starten. Mit `--tray` startet die App unsichtbar im Infobereich.
2. Tab **Einstellungen**: Monitor wählen, Quellen mit Namen und Anschluss eintragen
   (Standard: „PC“ = DisplayPort 1, „Switch 2“ = HDMI 1), **Speichern**.
3. Tab **Umschalten** oder Rechtsklick auf das Icon: Quelle wählen.
4. Tab **Info**: Version, Commit, Build-Zeitpunkt und Pfad der laufenden Exe, um zu prüfen,
   ob die neu gebaute Version läuft.

Minimieren oder Schließen legt die App in den Infobereich (abschaltbar). Beenden über das
Icon-Menü. Es läuft immer nur eine Instanz.

| Was                | Wo                                                                 |
|--------------------|--------------------------------------------------------------------|
| Einstellungen      | `%APPDATA%\DisplaySwitcher\settings.json`                          |
| Autostart          | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, Wert `DisplaySwitcher` |

## PowerShell-Skripte

Im Ordner `scripts/` liegen die ursprünglichen Skripte als Fallback und zum Testen:

- `Interaktiv.cmd`: Menü zum Auswählen von Monitor und Eingang, auch mit eigenen Werten.
- `Switch2.cmd` / `DP.cmd`: schalten Monitor 3 direkt auf HDMI 1 bzw. DisplayPort.
- `Monitor3-Umschalten.ps1 -Info`: liest nur den aktuellen Eingang.

Sie brauchen nur Windows PowerShell 5.1, kein .NET SDK.

## Projektstruktur

```
src/MonDdc.cs                 DDC/CI-Zugriff, gemeinsam für App und Skripte
src/DisplaySwitcher/          WinForms-App (Core = Logik, Platform = Hardware/Registry, Ui)
tests/DisplaySwitcher.Tests/  xUnit-Tests
scripts/                      PowerShell-Skripte
tools/New-AppIcon.ps1         erzeugt das App-Icon neu
docs/                         Design und Plan
```

Hinweise für Entwickler und Coding-Agents stehen in [AGENTS.md](AGENTS.md).

## Fehlerbehebung

- **`NU1100` beim Bauen** („kann nicht aufgelöst werden“): Es fehlt eine NuGet-Paketquelle. Die
  `nuget.config` im Repo trägt nuget.org ein; im Repo-Ordner bauen.
- **Build schlägt fehl, Datei gesperrt:** DisplaySwitcher läuft noch. Über das Tray-Menü beenden.
- **„Monitor nicht gefunden“ oder „VCP lesen fehlgeschlagen“:** DDC/CI im Monitor-Menü prüfen und
  in den Einstellungen den richtigen Monitor wählen.
- **Zurückschalten auf den PC klappt nicht:** Im Monitor-Menü die Eingangswahl auf **Auto** stellen.
  Mit festem Eingang reagiert der Monitor nicht auf DDC/CI, solange ein anderer Eingang aktiv ist.
