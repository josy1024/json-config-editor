# Changelog · json-config-editor

Was sich pro Version geändert hat. Neueste oben. Releases mit Zip und SHA256: [GitHub Releases](https://github.com/josy1024/json-config-editor/releases).

## Unreleased

## v0.6.0 – 01.01.2027

* Neu: .env-Modus für Skripte, ganz ohne JSON. `JsonConfigEditor.exe "<ordner>\.env"` oder `--base <repo>\tools\.env.example --user %APPDATA%\<app>\.env` öffnet die .env mit den Defaults aus `.example.env`/`.env.example` (gleichwertig, `.example.env` gewinnt). Kommentare direkt über einem Key werden Beschreibung, ein Kopfblock mit Leerzeile danach bleibt Kopf. Typen aus dem Default (Schalter, Zahl, Pfad, Text), `$env:VAR`/`${VAR}`/`%VAR%` bleiben roh gespeichert. Geschrieben wird immer die vollständige .env (Reihenfolge und Kommentare aus dem Beispiel, eigene Keys bleiben am Ende), Zurücksetzen schreibt den Default zurück. Kein Favoriten-Stern und keine Werte in Log oder F3 (Tokens). Beispiel: `samples/env/`

## v0.5.2 – 28.12.2026

Das Fenster bleibt auch bei Klicks auf eine gesperrte Datei bedienbar, und Hinweise stimmen nach dem Neuladen.

* Fix: Ändert sich die User-Datei von außen, während der Editor offen ist, zeigt er jetzt auch neue Hinweise und `_hinweis`-Texte, und behobene verschwinden. Bisher kamen sie erst beim nächsten Öffnen
* Fix: Zurücksetzen, Liste sortieren, Favoriten und Neuladen halten das Fenster bei gesperrter User-Datei nicht mehr an. Der Editor versucht es bis zu 1,5 s lang selbst nochmal, erst danach kommt die Meldung
* Entwicklung: `FieldViewModel` zerlegt in Karte, Pfad, Auswahl und Liste. Wer die DLL einbettet und direkt darauf zugreift: `ListItems` heißt jetzt `ListField.Items`, Pfad und Auswahl entsprechend `PathField` und `OptionField`. Ein Test baut die Oberfläche auf und findet kaputte Bindungen
* Entwicklung: Ein einfaches Descriptor-Attribut braucht keine eigene Zeile zum Übertragen mehr, und Tests melden, was bei einem neuen noch fehlt
* Entwicklung: `ConfigDocument` und `EditorViewModel` in kleinere Teile zerlegt, Bedienung unverändert. Die Filterregel steht jetzt an einer Stelle (`FieldFilter`)
* Entwicklung: Editor und Karte haben eigene Tests ohne Fenster (`JsonConfigEditor.Wpf.Tests`)
* Doku: [Architektur-Review vom 27.12.2026](docs/ARCHITEKTUR-REVIEW-2026-12-27.md)

## v0.5.1 – 27.12.2026

Ein Sicherheits-Fix, und das Fenster hängt nicht mehr.

* Sicherheit: "JSON direkt öffnen" und "Im Texteditor öffnen" starten nie mehr ein Skript. Zeigt ein Descriptor auf eine User-Datei wie `x.cmd`, öffnet sie sich in Notepad
* Fix: Schrieb die App einen Wert und hast du gleich danach (unter 0,3 s) einen anderen gespeichert, zeigte der Editor weiter den alten Wert der App. In der Datei stand alles richtig
* Fix: Das Fenster hing bei gesperrter User-Datei immer wieder etwa 1 s und bei nicht erreichbaren Netzwerkpfaden noch länger. Speichern wartet jetzt nicht mehr, Pfade werden im Hintergrund geprüft
* README: neuer Abschnitt "Sicherheit und Daten". Wichtig: "Kopieren" in den Debug-Infos (F3) nimmt den Inhalt der User-Datei mit
* README: aktuelles Bild, Dropdowns bei den Funktionen, Verweise auf Produkt und Roadmap
* Doku: [für wen der Editor ist](docs/PRODUCT.md), [Design](docs/DESIGN.md), [Roadmap](ROADMAP.md) und [Release-Ablauf](RELEASING.md) neu, SPEC auf dem Stand von v0.5.0
* Doku: [Sicherheit und Datenschutz](docs/SECURITY.md) neu, Stand der Funktionen in Produkt und Design
* Entwicklung: Speichern, neuer Versuch und Neuladen liegen in `Core` (`FieldEdit`, `UserFileSync`) und haben Tests. Verhalten unverändert
* Entwicklung: Jeder PR wird gebaut, getestet und mit echtem Fenster gestartet (`tools/Test-Startup.ps1`)

## v0.5.0 – 24.12.2026

* Neu: `--search <Text>` öffnet den Editor mit einem Suchtext, z. B. aus der Befehlspalette einer App. Das Feld mit genau diesem Namen bekommt kurz einen Rahmen, erweiterte Felder werden dafür eingeblendet, Filter gehen auf "Alle". Geht auch, wenn der Editor schon offen ist. In der DLL: `InitialSearch`
* Fix: `--section` tat nichts, wenn der Abschnitt nur erweiterte Felder hat oder gerade weggefiltert war. Jetzt wird er sichtbar
* Doku: [Editor in eine eigene App einbinden](docs/EINBINDEN.md), mit C#-Beispiel und Versionsprüfung
* Beispiele: TestApp hat den Abschnitt "Experimental" nur mit erweiterten Feldern

## v0.4.6 – 16.12.2026

Robuster bei halb kaputten Dateien.

* Fix: `null` bei Text- und Pfadfeldern galt bei `--validate` als Fehler ("Text erwartet, steht null")
* Fix: JSON-Fehler nennen Zeile und Position ab 1 wie jeder Texteditor ("Zeile 3, Position 12"), statt `LineNumber: 2 | BytePositionInLine: 11`
* Neu: Ersetzt die User- oder Machine-Datei einen Abschnitt durch einen einzelnen Wert (`{ "Audio": 5 }`) oder umgekehrt, kommt ein Hinweis; `--validate` meldet es als Fehler
* Neu: `"Locked"` in der Machine-Datei, das kein Objekt ist, wird nicht mehr still ignoriert, sondern gemeldet (die IT-Sperren greifen dann nicht)
* Neu: Eine leere Basisdatei gibt einen Hinweis statt einer leeren Seite ohne Erklärung
* Barrierefreiheit: Screenreader lesen in der Abschnittsliste nur den Namen ("Audio") statt `NavItem { Label = Audio, … }`

## v0.4.5 – 15.12.2026

* Fix: Eine Adresse wie `https://…` galt als Pfad (wegen `/`) und wurde rot als "ungültige Zeichen im Pfad" markiert. Werte mit `schema://` sind jetzt ein normales Textfeld

## v0.4.4 – 09.12.2026

* Neu: Auswahl als Dropdown mit `options` im Descriptor, Kurzform `["mic","global","mix"]` oder mit `label` und `description` pro Eintrag. Auswahl speichert sofort, Standard wählen entfernt den Key. Groß-/Kleinschreibung zählt nicht, geschrieben wird die Schreibweise aus dem Descriptor. Ein unbekannter Wert in der Datei erscheint als "⚠ … (unbekannt)" und wird nicht still überschrieben. `--validate` meldet einen Default außerhalb der Auswahl als Fehler, einen unbekannten User-Wert als Hinweis. Die Suche findet auch die Anzeigetexte der Auswahl
* Beispiele: TestApp zeigt Dropdowns in drei Formen (mit Beschreibung, Kurzform, Zahlen), das PraxisRecorder-Beispiel hat `Audio:Mode`
* Build: Die Version im exe-Manifest kommt jetzt automatisch aus der App-Version (`Directory.Build.props` bzw. Release-Tag). Bisher stand dort fix 1.0.0.0

## v0.4.3 – 25.11.2026

Neue App-Favoriten erreichen auch User mit eigenen Favoriten.

* Neue App-Favoriten kommen auch bei eigenen Favoriten dazu. Bisher galt: Hat der User einmal einen Stern geklickt, sieht er keine neuen Descriptor-Favoriten mehr (z. B. die Mikro-Prioliste in PraxisRecorder). Jetzt merkt sich der Editor die App-Favoriten (`_jsonConfigEditor.descriptorFavorites`), neue erscheinen an ihrer Stelle, selbst abgewählte bleiben weg
* Beispiele: TestApp zeigt sortierbare Listen (Tags, Endpoints mit `itemLabel`/`itemDetail`, Regions mit fester Reihenfolge), das PraxisRecorder-Beispiel die Mikro-Prioliste als Favorit
* README: Abschnitt Autor

## v0.4.2 – 25.11.2026

Listen sortieren, z. B. die Mikro-Prioliste von PraxisRecorder.

* Listen sortieren: Listen zeigen eine nummerierte Zeile pro Eintrag (Text = erste Text-Eigenschaft, z. B. `Name`), ▲ ▼ oder Alt+↑ ↓ ändern die Reihenfolge. Der Editor schreibt die ganze Liste in die User-Datei, jeder Eintrag bleibt unverändert (`Id`, `LastSeen` …). Hat die App die Liste inzwischen selbst geändert, wird der Eintrag per Inhalt wiedergefunden oder es kommt "bitte nochmal" statt einer falschen Reihenfolge
* Descriptor: neues Feldattribut `list` mit `reorder`, `itemLabel`, `itemDetail`. `list` ist damit nicht mehr "reserviert"
* Anzahl der Listeneinträge zählt jetzt wie `IConfiguration` (nach Index über alle Ebenen zusammengeführt)
* Suche findet auch Listeneinträge (z. B. "Jabra")

## v0.4.1 – 21.11.2026

Selbstheilung und tolerantes Verhalten, damit keine Einstellungen still verloren gehen.

* Kaputte User-Datei: Vor jedem Speichern liegt der letzte gültige Stand als `appsettings.local.json.bak` daneben. Neuer Knopf "Letzten guten Stand wiederherstellen", die kaputte Fassung bleibt als `.kaputt-<Datum>`
* Datei gerade gesperrt (Virenscanner, App schreibt): Wert bleibt im Feld, neuer Versuch alle 3 s. Beim Schließen Rückfrage, wenn noch Werte offen sind. Vorher war der Wert nur im Feld zu sehen, aber nicht gespeichert
* Descriptor: Falscher Typ an einer Stelle (`"min": "5"` …) kostet nur diesen Eintrag statt den ganzen Editor. `--validate` meldet es weiterhin
* Dateien in ANSI (Windows-1252) werden mit richtigen Umlauten gelesen, die User-Datei wird beim Speichern UTF-8. Hinweis, wenn die `appsettings.json` der App nicht UTF-8 ist
* Speichern auf die Platte gezwungen (sicher bei Stromausfall), keine halben tmp-Dateien mehr, alte eigene `*.tmp` werden beim Öffnen weggeräumt
* Zweiter Aufruf bei hängendem Editor: Meldung "reagiert nicht" (Exit 1) statt still zu beenden
* Kaputtes `_jsonConfigEditor` in der User-Datei wird beim Speichern der Favoriten ersetzt statt mit Fehler abzubrechen
* Doku: Exit-Codes mit Ursachen, Beispiel für IT-Sperren (`Locked`), eigene Favoriten, Hinweis zu Listen in `IConfiguration`

## v0.4.0 – 21.11.2026

* Eigene Favoriten: Stern an jedem Feld, gespeichert in der User-Datei (`_jsonConfigEditor.favorites`)
* Favoriten-Filter neben "Alle" und "Geändert", Trefferzahl bei der Suche
* Navigation links folgt dem Scrollen, sanfte Bewegung beim Springen zu einem Abschnitt
* Test-Configs unter `samples/testapp`

Hinweis: Die EXE aus diesem Tag meldet sich noch als 0.3.0 (Version in `Directory.Build.props` nicht angehoben).

## v0.3.0 – 21.11.2026

* F3: Debug-Infos (Aufruf, Version, verwendete Dateien, Inhalt der User-Datei) mit "Kopieren", Versionszeile verlinkt das GitHub-Projekt
* Pfadfelder: 📂 öffnet den Ordner im Explorer, Rechtsklick-Menü mit Ordner öffnen, Durchsuchen, Pfad kopieren
* App-Icon für EXE und Fenster

## v0.2.0 – 21.11.2026

* Ohne Parameter: öffnet die einzige `appsettings.editor.json` daneben direkt, sonst Startseite mit bekannten Apps (`apps.json` von IT, Paket und User, zuletzt geöffnet), Drag & Drop
* Nur zur Ansicht, wenn die User-Datei nicht beschreibbar ist
* Klare Meldungen statt Absturz: Dateien über 5 MB, Binärdateien, Ordner statt Datei, ungültige Pfade, doppelte Keys
* Log unter `%LOCALAPPDATA%\JsonConfigEditor\logs`

## v0.1.0 – 21.11.2026

Erste Version: Core, WPF-Oberfläche mit Fluent-Theme, EXE mit `--validate`, drei Ebenen mit IT-Sperren, Descriptor, sofortiges atomares Speichern, Tests.
