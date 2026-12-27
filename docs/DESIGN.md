# Design

Wie der Editor aussieht und was vor einer Änderung zu prüfen ist. Was die Teile tun, steht in der [SPEC, Abschnitt 6](SPEC.md#6-oberfläche).

![Editor mit der Beispiel-App](Screenshot.png)

## Grundsätze

* **Sieht aus wie Windows.** Fluent-Theme von .NET, hell und dunkel folgen dem System
* **Eine Karte pro Einstellung:** Name, Erklärung, Bedienelement, Herkunft
* **Farbe ist nie das einzige Zeichen.** Immer mit Symbol oder Text
* **Ruhig.** Akzentfarbe nur für das, was gerade zählt: Schalter an, Sprungziel, Tastaturfokus. Ein gewählter Filter ist fett und neutral hinterlegt

## Farben

Keine festen Farbwerte im Code, nur Pinsel aus dem Theme per `DynamicResource`. Heute hält sich der ganze Code daran, so passt hell und dunkel von selbst.

| Wofür | Pinsel |
|---|---|
| Karte | `CardBackgroundFillColorDefaultBrush`, Rand `CardStrokeColorDefaultBrush` |
| Nebentext | `TextFillColorSecondaryBrush` |
| Schalter an, Sprungziel, Tastaturfokus am Filter | `AccentFillColorDefaultBrush` |
| gesperrt 🔒, Favorit ★ | `SystemFillColorCautionBrush` |

## Größen und Schrift

Gemeinsame Stile liegen in [Styles.xaml](../src/JsonConfigEditor.Wpf/Themes/Styles.xaml): `Card`, `Badge`, `Switch`, `SecondaryText`, `IconText`. Erst dort nachsehen, bevor ein neuer entsteht.

* Fenster 1180 × 820, kleinstens 640 × 420. Karten zweispaltig, wenn die Ansicht mindestens 860 breit ist
* Seitentitel 20, Nebentext 12,5, Etiketten 11,5
* Ecken: Karte 6, Etikett 4
* Symbole aus "Segoe Fluent Icons" (Ersatz: "Segoe MDL2 Assets"), keine Bilddateien

## Texte

* Deutsch, kurz, ohne Fachwörter. Eine Meldung sagt, was los ist und was man tun kann
* Symbol-Knöpfe haben einen Tooltip und `AutomationProperties.Name`

## Stand (0.5.1)

| Was | Stand |
|---|---|
| Fluent-Theme, hell und dunkel nach Windows, alle Farben aus dem Theme | umgesetzt |
| Karten ein- oder zweispaltig je nach Breite | umgesetzt |
| Rahmen um das Sprungziel bei `--search`, verschwindet nach ein paar Sekunden | umgesetzt, [SPEC 8](SPEC.md#sprung-zu-einem-feld---search) |
| Listen sortieren mit ▲ ▼ und Alt+↑ ↓ | umgesetzt, [SPEC 5](SPEC.md#listen-sortieren) |
| Einträge in Listen hinzufügen und löschen | als Nächstes, noch ohne Entwurf und Spec |
| Texte in mehreren Sprachen | Idee, ohne Spec. Heute nur Deutsch |
| Hoher Kontrast in Windows | nicht geprüft |

## Vor einer Änderung an der Oberfläche

* [ ] hell und dunkel
* [ ] 100 % und 150 % Skalierung
* [ ] schmales Fenster (640 breit) und breites
* [ ] nur mit der Tastatur bedienbar
* [ ] Screenreader liest einen sinnvollen Namen
* [ ] lange Texte und Pfade brechen um oder kürzen, nichts verdeckt ein Bedienelement
* [ ] `tools\Test-Startup.ps1` ist grün
* [ ] Screenshot im PR
