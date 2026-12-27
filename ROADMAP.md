# Roadmap

Was offen ist. Fertiges steht im [CHANGELOG](CHANGELOG.md), genaues Verhalten in der [SPEC](docs/SPEC.md).

## Als Nächstes

* **Listen bearbeiten:** Einträge hinzufügen und löschen, Vorschläge von der App per `provider` (z. B. alle angesteckten Mikros). Sortieren geht schon. Vor dem Bauen braucht es eine Spec

## Ideen

Noch nicht zugesagt und nicht gereiht.

### Für Anwender

* Auswahl aus einem Ordner (`optionsFromGlob`), z. B. Whisper-Modelle aus dem Modellordner
* Mehrsprachigkeit: Texte der Oberfläche und Descriptor-Labels pro Sprache

### Für die IT

* Admin-Modus: Machine-Datei schreiben, Werte sperren. Derzeit nicht so wichtig
* Registry/ADMX-Policies (`HKLM\Software\Policies\<App>`)
* winget-Paket für die EXE

### Für Entwickler

* JSON Schema für den Descriptor: Vorschläge und Fehler beim Tippen in VS Code ([Vorschlag](docs/VORSCHLAG-json-schema.md))
* NuGet-Paket für die DLL
* Entwicklermodus: `advanced` pro Feld im Editor umstellen. Diese Angaben bleiben getrennt von den Einstellungswerten, und der Modus bleibt getrennt vom Admin-Modus

### Am Projekt

* Release-Text aus dem CHANGELOG nehmen, statt ihn von GitHub erzeugen zu lassen
* EXE signieren. Bis dahin warnt Windows SmartScreen beim ersten Start
