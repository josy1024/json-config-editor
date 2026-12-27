# Produkt

Einstellungen einer App ändern, ohne JSON anzufassen und ohne dass ein Update sie überschreibt.

## Für wen

| Wer | Was er davon hat |
|---|---|
| Anwender | Schalter, Zahlen und Pfade mit Prüfung statt einer Textdatei. Man sieht, woher ein Wert kommt, und kommt mit ↺ zurück |
| IT | Vorgaben und Sperren für alle am Rechner, Prüfung ohne Fenster (`--validate`), klare Exit-Codes |
| App-Entwickler | eine fertige Einstellungsseite: Descriptor daneben legen, EXE starten |

## Für wen nicht

* wer beliebige JSON-Dateien oder JSON-Schemas bearbeiten will
* wer die `appsettings.json` der App selbst ändern will: die bleibt unberührt
* andere Systeme als Windows

## Was immer gilt

* **Nichts geht still verloren.** Speichern ist atomar, der letzte gute Stand liegt daneben, eine kaputte Datei wird nie überschrieben
* **Nur Abweichungen.** Neue Standardwerte einer App kommen beim Anwender an, solange er sie nicht selbst geändert hat
* **Ehrlich.** Gesperrt, kaputt, nur Ansicht: Der Editor sagt, was los ist und warum
* **Ohne Zutun nutzbar.** Der Descriptor ist optional, ohne ihn erkennt der Editor die Felder selbst

## Wer ihn benutzt

[PraxisRecorder](https://github.com/josy1024/audiorecord2text) (erste Anwendung) und [audiosynth](https://github.com/josy1024/audiosynth), beide als eigene EXE.

## Was zuerst kommt

Anwender vor IT: Als Nächstes kommt das Bearbeiten von Listen. Der Admin-Modus ist derzeit nicht so wichtig (josy1024, 27.12.2026). Reihenfolge in der [ROADMAP](../ROADMAP.md).

## Stand (0.5.2)

| Was | Stand | Spec |
|---|---|---|
| Einstellungen ansehen, ändern, zurücksetzen, mit Prüfung | umgesetzt | [SPEC 3, 4 und 6](SPEC.md#3-layer-modell) |
| Sicher speichern, letzten guten Stand zurückholen | umgesetzt | [SPEC 7](SPEC.md#7-speichern) |
| Suche, Favoriten, Sprung aus der App direkt zu einem Feld | umgesetzt | [SPEC 5, 6 und 8](SPEC.md#sprung-zu-einem-feld---search) |
| Feste Auswahl, Listen sortieren | umgesetzt | [SPEC 5](SPEC.md#auswahl-options) |
| Vorgaben und Sperren der IT anzeigen, `--validate` | umgesetzt | [SPEC 3 und 8](SPEC.md#8-kommandozeile-exe) |
| Startseite mit allen bekannten Apps | umgesetzt | [SPEC 8a](SPEC.md#8a-ohne-parameter-doppelklick-auto-öffnen-und-startseite) |
| Einträge in Listen hinzufügen und löschen | als Nächstes | **fehlt**, vor dem Bauen nötig |
| JSON Schema für den Descriptor | Idee | [Vorschlag](VORSCHLAG-json-schema.md), nicht entschieden |
| Admin-Modus, Auswahl aus einem Ordner, mehrere Sprachen | Ideen | keine |

Sicherheit und Datenschutz: [SECURITY](SECURITY.md).

## Offene Frage

Woran merken wir, dass er bei Anwendern ankommt? Bisher gibt es dafür kein Maß.
