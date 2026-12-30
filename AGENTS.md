# json-config-editor für Agents

WPF-Editor für `appsettings.json`, .NET 10, Windows. Was er können muss, steht in [docs/SPEC.md](docs/SPEC.md). Sprache in Doku, Oberfläche und Commits: Deutsch.

## Bauen und testen

```powershell
dotnet build JsonConfigEditor.sln -c Release -warnaserror
dotnet test JsonConfigEditor.sln -c Release --no-build
```

Danach die EXE wirklich starten. Der Test öffnet beide Beispiele und die Startseite und schaut ins Log:

```powershell
.\tools\Test-Startup.ps1 -Exe .\src\JsonConfigEditor.App\bin\Release\net10.0-windows\JsonConfigEditor.exe
```

`dev\testing.cmd` baut, testet und startet in einem Schritt. Die CI macht bei jedem PR dasselbe ([ci.yml](.github/workflows/ci.yml)).

## Stolperfallen

* **Unit-Tests öffnen kein Fenster.** `JsonConfigEditor.Tests` deckt `Core` und `CommandLine.cs` ab, `JsonConfigEditor.Wpf.Tests` die ViewModels und die Bindungen in XAML. Tasten und Fokus prüft keiner davon. Neue Logik gehört nach `Core`
* **Fehler im Fenster beenden die App nicht.** Sie zeigt eine Meldung und läuft weiter. Ob ein Start sauber war, steht im Log unter `%LOCALAPPDATA%\JsonConfigEditor\logs`
* **Asset-Namen am Release nie ändern.** Andere Apps bauen die Download-URL aus der Version zusammen
* **Alte Versionen sprechen mit.** Descriptor nur additiv erweitern. Zweiter Aufruf und offenes Fenster können verschiedene Versionen sein (Named Pipe, SPEC 8b)
* **Geschrieben wird nur die User-Datei**, atomar und nur Abweichungen. Unbekannte Keys bleiben erhalten
* **Ins Log kommen Keys und Pfade, nie Werte**
* Zum Ausprobieren immer `--user "$env:TEMP\jce-test.json"`, sonst änderst du echte Einstellungen
* Die Version steht nur in `Directory.Build.props`, Manifest und EXE lesen sie von dort

## Arbeitsweise

* Bedienung, Texte, Tasten und Namen entscheidet josy1024. Vorher fragen, mit Empfehlung
* Ein Thema pro Branch und PR. Bei grüner CI dürfen Agents nach `main` mergen, Tag und Release macht josy1024
* Ein Fehler bekommt zuerst einen Test, der am alten Code rot ist. Geht das nicht (Taste, Fenster), steht der Handtest im PR
* Ändert sich ein Verhalten, ändern sich im selben PR: SPEC, README, `--help`, [CHANGELOG](CHANGELOG.md) unter "Unreleased" und die Beispiele in `samples/`
* Vor einer Änderung an der Oberfläche: Checkliste in [docs/DESIGN.md](docs/DESIGN.md)

## Wo steht was

| Frage | Datei |
|---|---|
| Bedienung, Optionen, Descriptor | [README.md](README.md) |
| genaues Verhalten | [docs/SPEC.md](docs/SPEC.md) |
| für wen, was nicht | [docs/PRODUCT.md](docs/PRODUCT.md) |
| Aufbau des Codes | [docs/ARCHITEKTUR.md](docs/ARCHITEKTUR.md) |
| Aussehen | [docs/DESIGN.md](docs/DESIGN.md) |
| Sicherheit, Datenschutz | [docs/SECURITY.md](docs/SECURITY.md) |
| was kommt | [ROADMAP.md](ROADMAP.md) |
| Release | [RELEASING.md](RELEASING.md) |
| in andere Apps einbinden | [docs/EINBINDEN.md](docs/EINBINDEN.md) |
