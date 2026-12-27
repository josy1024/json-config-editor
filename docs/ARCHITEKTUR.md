# Architektur

Drei Schichten, Abhängigkeiten nur nach unten: `App` (die EXE) → `Wpf` (das Fenster) → `Core` (die Logik, ohne WPF). Genaues Verhalten steht in der [SPEC](SPEC.md).

![Code-Überblick](architektur.svg)

## Ablauf

* **Laden:** `LayerReader` liest Basisdatei, Machine-Datei und User-Datei. `ConfigDocument` legt sie übereinander: Basis < Machine < User < Sperren der IT. `FieldDetector` errät Typ und Label, `DescriptorApplier` setzt darüber, was im Descriptor steht
* **Speichern:** `FieldEdit` prüft den Text, `ConfigWriter` liest die User-Datei frisch, ändert einen Key und ersetzt sie atomar. Ist sie gesperrt, bleibt der Wert gemerkt, und das ViewModel versucht es per Timer nochmal
* **Neuladen:** `UserFileWatcher` meldet eine Änderung. `UserFileSync` entscheidet, ob es das eigene Schreiben war. Werte, Favoriten und Hinweise kommen danach über denselben Weg wie beim Öffnen
* **Anzeigen:** `FieldFilter` entscheidet, welche Karte sichtbar ist. Liste, Zähler und Sprung nutzen dieselbe Regel

## Muster

| Muster | Wo |
|---|---|
| MVVM mit Commands | `EditorViewModel`, `FieldViewModel`, `RelayCommand` |
| Ebenen wie bei `IConfiguration` | `ConfigDocument` |
| Oberfläche aus Metadaten | `EditorDescriptor`, `DescriptorApplier` |
| Reine Regeln ohne Oberfläche | `FieldFilter`, `FieldJump`, `FieldDetector`, `FavoriteMerge` |
| Schmale Schnittstelle | `IFieldHost`: was eine Karte vom Editor braucht |
| Fabrikmethode | `ConfigDocument.Load`, `AppCatalog.Load` |
| Beobachter | `Saved`, `ConfigWriter.Written`, `FileSystemWatcher` |
| Ein Fenster pro User-Datei | `SingleInstance` |
| Atomar schreiben, `.bak`, neuer Versuch | `AtomicFile`, `ConfigWriter`, `FieldEdit` |

Kein DI-Container. Eine Schnittstelle gibt es nur dort, wo ein Test sie braucht (`IFieldHost`). Das reicht bei dieser Größe.

## Bekannte Schwachstellen

Hintergrund: [Review vom 27.12.2026](ARCHITEKTUR-REVIEW-2026-12-27.md).

* **Neues Descriptor-Attribut:** braucht oft noch Änderungen an mehreren Stellen (`EditorDescriptor`, `DescriptorApplier`, `ConfigField`, Karte, XAML)
* **Globaler Zustand:** `Log`, `SingleInstance.Timeout` und `ConfigWriter.Written` sind statisch. Tests, die daran drehen, dürfen nicht parallel laufen
* **Lücke beim Speichern:** Schreibt die App genau zwischen Lesen und Ersetzen, geht ihre Änderung verloren. Der Moment ist sehr kurz, abgesichert ist er nicht
* **Warten bei gesperrter Datei:** Zurücksetzen, Liste verschieben, Favoriten und Neuladen halten das Fenster noch kurz an
* **Wenig Tests für das Fenster:** Die ViewModels haben erste Tests. XAML, Tasten, Fokus und Dialoge prüft nur der Starttest oder die Hand

Ändert sich der Aufbau, ändern sich Text und `architektur.svg` im selben PR.
