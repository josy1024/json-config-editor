# Architektur-Review

* **Zeitpunkt:** 27.12.2026, 23:31 Uhr
* **Stand:** Version 0.5.1, Commit `38f8c5c`
* **Von:** Claude, aus dem Code gelesen
* **Gilt für diesen Zeitpunkt** und wird nicht nachgezogen. Der aktuelle Aufbau steht in [ARCHITEKTUR](ARCHITEKTUR.md)

> **Nachtrag vom selben Tag:** Alle sechs Schritte sind umgesetzt, der Fehler ist behoben. Der Text unten beschreibt den Stand davor.

## Kurz gesagt

Der Kern ist vorzeigbar, vor allem das Speichern. Zwei Klassen machen zu viel: `ConfigDocument` (592 Zeilen) und `EditorViewModel` (715 Zeilen). Beide lassen sich in kleinen Schritten zerlegen, ein Umbau in einem Zug ist nicht nötig.

## Muster zum Herzeigen

| Muster | Wo | Was man daran zeigt |
|---|---|---|
| Logik getrennt von der Oberfläche (Functional Core, Imperative Shell) | `FieldEdit`, `FieldJump` | `Core` entscheidet, das Fenster liefert nur Timer und Tasten. Darum ohne WPF testbar |
| Atomar schreiben, mit Sicherung und neuem Versuch | `AtomicFile`, `ConfigWriter` | erst Temp-Datei, dann umbenennen: nie eine halbe Datei |
| Oberfläche aus Metadaten | `EditorDescriptor` | neue App = eine JSON-Datei, kein Code. Ein Tippfehler kostet nur diesen Eintrag |
| Ebenen (Layered Configuration) | `ConfigDocument` | Standard, IT-Vorgabe, eigener Wert, IT-Sperre. Gespeichert wird nur, was abweicht |
| Ein Fenster pro Datei, Nachricht an das offene | `SingleInstance` | Mutex und Named Pipe, das Format verstehen auch ältere Versionen |

Solides Handwerk: MVVM mit Commands, Beobachter (`UserFileSync`), Ergebnis statt Exception (`SaveOutcome`, `ReloadResult`), Fabrikmethode, unveränderliche Records.

**Bestes Beispiel:** `FieldEdit` → `ConfigWriter` → `AtomicFile`. Der Virenscanner sperrt die Datei, und der getippte Wert geht trotzdem nicht verloren.

## Gefundener Fehler

**Neue Hinweise gehen beim Neuladen verloren.** `ConfigDocument.Reload()` aktualisiert Werte und Favoriten, aber nicht `Warnings`, `RootHint` und die Hinweise der Abschnitte.

Nachgestellt: Die User-Datei ist beim Öffnen in Ordnung und wird dann von außen zu `{ "_hinweis": "neu", "Audio": 5 }`. Nach `Reload()` gibt es 0 Hinweise, nach neuem Öffnen 1 und dazu den Hinweistext. Umgekehrt bleibt wohl auch ein behobener Hinweis stehen, das ist nur gelesen.

Ursache ist der Aufbau: `Build()` und `Reload()` sind zwei Wege, die dasselbe Ergebnis liefern sollen.

## ConfigDocument

Heute stecken sechs Aufgaben in einer Klasse. Vorschlag:

| Neu (alles `internal` in `Core`) | Übernimmt | Gewinn |
|---|---|---|
| `LayerReader` | `ReadLayers`, `Flatten`, `FindShapeConflicts`, `ReadUserFavorites` | einziger Teil, der Dateien liest. Liefert Ebenen und Hinweise als ein Ergebnis |
| `FieldDetector` | `Detect`, `LooksLikePath`, `MakeLabel`, `SplitCamel` | reine Funktionen, sofort verschiebbar |
| `DescriptorApplier` | `Apply` und die Descriptor-Hinweise | ein Ort für neue Attribute |
| `FavoriteMerge` | `EffectiveFavorites` | reine Regel, ist heute schon getestet |

`ConfigDocument` behält Zustand und Suche nach Feldern. `Load` und `Reload` nehmen denselben Weg für alles, was sich ändern kann: Werte, Favoriten, Hinweise. Damit ist der Fehler oben mit behoben.

Die öffentliche API bleibt gleich, Apps mit eingebetteter DLL merken nichts.

**Später, nur bei Bedarf:** `ConfigField` hat vier Paare `HasX`/`XValue`. Eine Liste von Ebenen wäre sauberer, lohnt sich aber erst, wenn eine fünfte Ebene kommt (Registry/ADMX steht in der [ROADMAP](../ROADMAP.md)).

## EditorViewModel

| Neu | Übernimmt | Gewinn |
|---|---|---|
| `FieldFilter` in `Core` | Suche, Geändert, Favoriten, Erweitert | Regel ohne WPF testbar |
| `UserFileWatcher` | `FileSystemWatcher`, Entprellen, Wechsel auf den UI-Thread | das ViewModel bekommt nur noch "Datei hat sich geändert" |
| `UserFileCommands` | Öffnen, Ordner, Sicherung, Wiederherstellen | rund 70 Zeilen weniger, eigenes Thema |
| `IFieldHost` | was `FieldViewModel` vom Editor braucht | löst den Kreis zwischen den beiden ViewModels |

**`FieldFilter` bringt am meisten.** Die Regel "versteckt, außer es ist Favorit" steht heute an vier Stellen, die für erweiterte Felder an drei. Wer eine vergisst, zeigt falsche Zahlen oder versteckt Treffer. Dazu sind `_changedOnly` und `_favoritesOnly` zwei Schalter, die sich gegenseitig ausschalten müssen. Ein Enum `Alle | Geändert | Favoriten` macht den falschen Zustand unmöglich.

**`IFieldHost` ist die eine Schnittstelle, die sich lohnt.** `FieldViewModel` kennt den ganzen Editor, nutzt aber nur wenige Teile (Dokument, Info-Zeile, Gespeichert-Meldung, Neuladen, Favorit). Mit einem kleinen Ersatz im Test lässt sich ein Feld ohne Editor prüfen. Dafür braucht es ein Testprojekt für `net10.0-windows`.

Außerdem gehören `SectionViewModel`, `ChipViewModel` und `NavItem` in eigene Dateien.

## Reihenfolge

Ein Schritt pro PR, Verhalten unverändert, außer bei Schritt 1.

| # | Schritt | Größe | Warum hier |
|---|---|---|---|
| 1 | Fehler beim Neuladen beheben, Test zuerst | klein | Anwender merken ihn |
| 2 | `FieldFilter` nach `Core`, mit Tests | klein | größter Gewinn pro Zeile |
| 3 | `FieldDetector` und `DescriptorApplier` herauslösen | klein | vor "Listen bearbeiten", das neue Attribute bringt |
| 4 | `LayerReader` herauslösen | mittel | danach ist `ConfigDocument` übersichtlich |
| 5 | `UserFileWatcher` und `UserFileCommands` | mittel | nur Verschieben, wenig Risiko |
| 6 | `IFieldHost` und Tests für ViewModels | mittel | erst sinnvoll nach 2 und 5 |

**Empfehlung:** 1 bis 3 vor dem Bearbeiten von Listen machen, 4 bis 6 danach oder wenn man die Stelle ohnehin anfasst.

## Was wir lassen

* **DI-Container:** Bei drei Projekten und einem Fenster bringt er nur Umwege
* **MVVM-Toolkit:** `ObservableObject` und `RelayCommand` sind klein und fertig. Ohne fremdes Paket bleibt die EXE schlank
* **Event-Bus:** Er würde den Ablauf verstecken, den man heute noch lesen kann
* **Teilen in `partial`-Dateien:** kürzere Dateien, aber dieselbe Klasse mit denselben Aufgaben
