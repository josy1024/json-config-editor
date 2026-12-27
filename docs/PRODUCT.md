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

## Offene Frage

Woran merken wir, dass er bei Anwendern ankommt? Bisher gibt es dafür kein Maß.
