# Architektur

Drei Schichten, Abhängigkeiten nur nach unten: `App` (die EXE) → `Wpf` (das Fenster) → `Core` (die Logik, ohne WPF). Genaues Verhalten steht in der [SPEC](SPEC.md).

![Code-Überblick](architektur.svg)

## Ablauf

* **Laden:** `ConfigDocument` legt Basisdatei < Machine-Datei < User-Datei < Sperren der IT übereinander. Der Descriptor bringt Labels, Typen und Auswahl dazu
* **Speichern:** `FieldEdit` prüft den Text, `ConfigWriter` liest die User-Datei frisch, ändert einen Key und ersetzt sie atomar. Ist sie gesperrt, bleibt der Wert gemerkt, und das ViewModel versucht es per Timer nochmal
* **Neuladen:** Der Watcher im `EditorViewModel` meldet eine Änderung. `UserFileSync` entscheidet, ob es das eigene Schreiben war

## Muster

| Muster | Wo |
|---|---|
| MVVM mit Commands | `EditorViewModel`, `FieldViewModel`, `RelayCommand` |
| Ebenen wie bei `IConfiguration` | `ConfigDocument` |
| Oberfläche aus Metadaten | `EditorDescriptor` |
| Fabrikmethode | `ConfigDocument.Load`, `AppCatalog.Load` |
| Beobachter | `Saved`, `ConfigWriter.Written`, `FileSystemWatcher` |
| Ein Fenster pro User-Datei | `SingleInstance` |
| Atomar schreiben, `.bak`, neuer Versuch | `AtomicFile`, `ConfigWriter`, `FieldEdit` |

Kein DI-Container und keine Interfaces, das reicht bei dieser Größe.

## Bekannte Schwachstellen

* **`ConfigDocument` macht zu viel:** lesen, zusammenführen, Typ erkennen, Descriptor anwenden, Labels, Favoriten. Ein neues Descriptor-Attribut braucht oft Änderungen an rund fünf Stellen
* **Globaler Zustand:** `Log`, `SingleInstance.Timeout` und `ConfigWriter.Written` sind statisch. Tests, die daran drehen, dürfen nicht parallel laufen
* **Lücke beim Speichern:** Schreibt die App genau zwischen Lesen und Ersetzen, geht ihre Änderung verloren. Der Moment ist sehr kurz, abgesichert ist er nicht
* **Warten bei gesperrter Datei:** Zurücksetzen, Liste verschieben, Favoriten und Neuladen halten das Fenster noch kurz an
* **ViewModels ohne Unit-Tests:** Filter, Sprung und Dialoge hängen an WPF

Ändert sich der Aufbau, ändern sich Text und `architektur.svg` im selben PR.
