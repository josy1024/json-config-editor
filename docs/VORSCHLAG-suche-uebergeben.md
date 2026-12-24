# Vorschlag: Suche beim Start übergeben (`--search`)

- **Status:** gebaut mit vier Änderungen, ab 0.5.0. Anleitung für Apps: [EINBINDEN.md](EINBINDEN.md). Es gilt die [SPEC, Sprung zu einem Feld](SPEC.md#sprung-zu-einem-feld---search), dieser Text ist nur noch der Weg dorthin. Anders als hier: Fokus bleibt im Suchfeld, exakter Name gewinnt, Suchtext in eigener Zeile der Pipe (alte Editoren springen weiter zum Abschnitt), `--section` allein zeigt auch rein erweiterte Abschnitte
- **Anlass:** AudioSynth hat eine Befehlspalette `>_` (Ctrl+K). Sie findet auch Einstellungen und öffnet dann diesen Editor.
- **Betrifft:** [SPEC.md, Abschnitt 8](SPEC.md)

## Was heute schon geht

AudioSynth startet den Editor mit `--section Audio`. Er öffnet beim richtigen Abschnitt, auch wenn er schon offen ist.

Zwei Lücken bleiben:

1. **Das Feld selbst muss man noch suchen.** In „Default sound“ sind das über 40 Felder.
2. **Erweiterte Felder bleiben unsichtbar.** Hat ein Abschnitt nur erweiterte Felder (bei AudioSynth MIDI und Tools), passiert beim Sprung gar nichts.

## Vorschlag

```
JsonConfigEditor.exe "<descriptor>" --section Audio --search "Latency" --owner-pid 1234
```

- Der Text steht sichtbar im Suchfeld, die Liste ist gefiltert. Esc löscht ihn wie gewohnt.
- Gibt es Treffer nur in erweiterten Feldern, schaltet der Editor „Erweitert anzeigen“ dafür ein.
- Filter wie „Geändert“ oder „Favoriten“ gehen auf „Alle“ zurück, sonst wäre der Treffer versteckt.
- Bei genau einem Treffer bekommt das Feld den Fokus. Geändert wird nichts.
- Ohne Treffer bleibt der Text stehen, und die normale „nichts gefunden“-Anzeige erscheint.

**Was die App übergibt:** den Namen des Feldes aus dem Descriptor, nicht das getippte Wort. Wer in der Palette `latenz` tippt,
bekommt `--search "Latency"`. Der Editor kennt das deutsche Wort nicht und fände sonst nichts.

## Wenn der Editor schon offen ist

Der zweite Aufruf schickt heute eine Zeile mit dem Abschnitt über die Named Pipe. Neu: `Abschnitt<Tab>Suchtext`.

| Zweiter Aufruf | Offener Editor | Ergebnis |
| --- | --- | --- |
| neu | neu | springt und sucht |
| alt | neu | nur Abschnitt, wie heute |
| neu | alt | kommt nach vorne, springt aber nicht (Abschnitt mit Tab ist ihm unbekannt) |

Zeilenumbrüche und Tabs im Suchtext werden zu Leerzeichen. Ungespeicherte Änderungen bleiben, die Suche blendet nur aus.

## Alte Versionen

Bis 0.4.6 bricht der Editor bei `--search` mit „Unbekannte Option“ (Exit-Code 3) ab. Die App darf den Parameter also nur
schicken, wenn die EXE neu genug ist. AudioSynth liest dafür die Dateiversion der EXE. Ist sie älter, bleibt es bei `--section`.

## Verworfen

- **`--field Audio:LatencyMs`** (genau dieses Feld): treffsicherer, aber man sieht nicht, warum die Liste so aussieht, und es braucht
  eine eigene Hervorhebung. Kann später dazukommen.
- **Getipptes Wort übergeben:** scheitert an deutschen Wörtern, solange die Labels englisch sind.
- **Suchwörter im Descriptor** (`"keywords": ["Latenz"]`): schön für alle Apps, aber ein eigenes Thema. Dann könnte AudioSynth
  seine deutsche Wortliste hierher verschieben.

## Aufwand

| Wo | Was |
| --- | --- |
| `CommandLine.cs`, `ConfigEditorOptions.cs` | `--search`, `InitialSearch`, Hilfetext |
| `SingleInstance.cs`, `Program.cs`, `ConfigEditorWindow.cs` | Suchtext mitschicken und annehmen |
| `EditorViewModel.cs`, `ConfigEditorView.xaml.cs` | suchen, Filter zurücksetzen, Fokus |
| Tests | Parameter, Pipe alt/neu, erweiterter Treffer, kein Treffer |
| Release | 0.5.0 |
| AudioSynth, danach | `--search` bei passender Version, neue Version und SHA256 eintragen |

## Offene Fragen

1. `--search` wie oben? *Empfehlung: ja.*
2. Soll „Erweitert anzeigen“ nach so einem Sprung an bleiben? *Empfehlung: nur für dieses Fenster, nicht speichern.*
3. Findet die Palette nichts: eine letzte Zeile „In Settings suchen: …“ anbieten? *Empfehlung: erst später, meist gibt es dort auch keinen Treffer.*
