# Roadmap

Was offen ist. Fertiges steht im [CHANGELOG](CHANGELOG.md), genaues Verhalten in der [SPEC](docs/SPEC.md). Die Punkte sind Ideen, noch nicht zugesagt und nicht gereiht.

## Für Anwender

* Listen: Einträge hinzufügen und löschen, Vorschläge von der App per `provider` (z. B. alle angesteckten Mikros)
* Auswahl aus einem Ordner (`optionsFromGlob`), z. B. Whisper-Modelle aus dem Modellordner
* Mehrsprachigkeit: Texte der Oberfläche und Descriptor-Labels pro Sprache

## Für die IT

* Admin-Modus: Machine-Datei schreiben, Werte sperren
* Registry/ADMX-Policies (`HKLM\Software\Policies\<App>`)
* winget-Paket für die EXE

## Für Entwickler

* NuGet-Paket für die DLL
* Entwicklermodus: `advanced` pro Feld im Editor umstellen. Diese Angaben bleiben getrennt von den Einstellungswerten, und der Modus bleibt getrennt vom Admin-Modus

## Am Projekt

* Release-Text aus dem CHANGELOG nehmen, statt ihn von GitHub erzeugen zu lassen
* EXE signieren. Bis dahin warnt Windows SmartScreen beim ersten Start
