# Sicherheit und Datenschutz

Stand 27.12.2026, Version 0.5.0 und was unter "Unreleased" im [CHANGELOG](../CHANGELOG.md) steht. Aus dem Code gelesen, kein Audit.

## Was geschützt wird

Die Einstellungen des Anwenders, die Vorgaben der IT und der Rechner, auf dem der Editor läuft. Konten, Passwörter oder Server gibt es nicht.

## Wem der Editor vertraut

**Der Descriptor gehört zur App.** Er bestimmt, welche Datei gelesen, geschrieben und mit "JSON direkt öffnen" geöffnet wird. Einen Descriptor aus unbekannter Quelle deshalb nicht öffnen, so wie man auch ein unbekanntes Programm nicht startet.

**Sperren setzt die App durch, nicht der Editor.** Er schreibt gesperrte Werte nie, aber wer die User-Datei von Hand ändert, kommt daran vorbei. Die App muss `Locked` als letzte Ebene laden ([README](../README.md#in-eigene-app-einbinden)).

## Umgesetzt

| Thema | Was gilt | Genauer |
|---|---|---|
| Rechte | läuft als normaler Benutzer, verlangt nie Admin | `app.manifest` |
| Netz | keine eigene Verbindung, keine Telemetrie, keine Update-Prüfung. Links öffnen den Browser. Liegt ein Pfad auf einem Netzlaufwerk, greift Windows darauf zu | |
| Schreiben | von den Einstellungen nur die User-Datei, atomar, letzter guter Stand als `.bak`. Basis, Machine und Descriptor sind als Ziel gesperrt | [SPEC 7](SPEC.md#7-speichern) |
| Kaputte Datei | wird nie überschrieben | [SPEC 7](SPEC.md#7-speichern) |
| Eingaben | höchstens 5 MB, keine Binärdateien, ungültige Zeichen im Pfad werden abgelehnt | [SPEC 8b](SPEC.md#8b-robustheit) |
| Datei im Texteditor öffnen | nur `.json` und `.log` öffnet das Standardprogramm, alles andere Notepad. Ein Skript wird nie gestartet (nach 0.5.0) | [SPEC 8b](SPEC.md#8b-robustheit) |
| Zweiter Aufruf | die Named Pipe nimmt nur denselben Windows-Benutzer an. Sie kann zu einem Abschnitt springen und suchen, aber keinen Wert ändern | [SPEC 8b](SPEC.md#8b-robustheit) |
| Download | `SHA256SUMS.txt` an jedem Release, Apps prüfen den Hash vor dem Start | [EINBINDEN](EINBINDEN.md#version-festlegen-und-laden) |
| Abhängigkeiten | die ausgelieferte EXE nutzt keine fremden NuGet-Pakete, nur .NET. xUnit steckt nur in den Tests | `Directory.Packages.props` |

## Was wo liegt

| Was | Wo |
|---|---|
| eigene Werte, letzter guter Stand (`.bak`), kaputte Fassungen (`.kaputt-<datum>`) | neben der User-Datei, meist `%APPDATA%\<App>` |
| Liste der Apps, zuletzt geöffnet | `%APPDATA%\JsonConfigEditor` |
| Log, 7 Tage | `%LOCALAPPDATA%\JsonConfigEditor\logs` |

* **Im Log stehen Keys und Pfade, keine Einstellungswerte.** Der Aufruf steht mit allen Parametern drin, also auch der Text von `--search`
* **F3 zeigt den Inhalt der User-Datei** (bis 8.000 Zeichen), dazu Pfade mit dem Windows-Namen. Vor dem Kopieren in ein Ticket durchlesen
* **Keine Passwörter oder Tokens in die Einstellungen.** Der Editor zeigt alles im Klartext, und so liegt es auch in der Datei und in der `.bak`

## Offen

| Was | Warum | Stand |
|---|---|---|
| Private Meldung auf GitHub | heute gibt es keinen vertraulichen Weg | ausgeschaltet, entscheidet josy1024 |
| Dependabot-Updates | meldet veraltete Test-Pakete und Actions | ausgeschaltet, entscheidet josy1024 |
| EXE signieren | SmartScreen warnt, und der Hash liegt am selben Ort wie die Zip | [ROADMAP](../ROADMAP.md), keine Spec |
| GitHub Actions auf Commit festlegen | im Release-Workflow stehen nur Versions-Tags wie `@v4`, die sich verschieben lassen | keine Spec |
| Geheime Werte (verdeckt anzeigen, verschlüsselt ablegen) | gibt es nicht, siehe oben | nicht geplant |

## Ein Problem melden

Bis die private Meldung eingeschaltet ist: ein [Issue](https://github.com/josy1024/json-config-editor/issues) **ohne Details** anlegen und um Kontakt bitten.
