# Vorschlag: JSON Schema für den Descriptor

- **Status:** Entwurf, noch nicht entschieden und nicht gebaut. Zeitpunkt: next drop, wenn josy1024 zustimmt
- **Für wen:** App-Entwickler, die eine `appsettings.editor.json` schreiben. Anwender merken davon nichts
- **Betrifft:** [SPEC 5, Descriptor](SPEC.md#5-descriptor-appsettingseditorjson)

## Worum es geht

Ein JSON Schema beschreibt, welche Einträge der Descriptor haben darf. VS Code und Visual Studio schlagen sie damit beim Tippen vor und unterstreichen Fehler.

Heute fällt ein Tippfehler wie `"lable"` erst bei `--validate` auf.

Das widerspricht [PRODUCT](PRODUCT.md) nicht: Der Editor bearbeitet weiterhin keine beliebigen JSON Schemas. Das Schema beschreibt nur unser eigenes Format.

## Vorschlag

1. **Eine Datei im Repo:** `schema/appsettings.editor.schema.json`, Entwurf unten.
2. **Der Editor erlaubt `"$schema"` im Descriptor.** Bis 0.5.1 meldet `--validate` dafür "unbekannte Einträge $schema" und endet mit Exit-Code 4. Das würde den Build einer App rot machen.
3. **Apps verweisen auf die Version, die sie auch ausliefern.** So schlägt VS Code nichts vor, was der Editor der App noch nicht kennt:

```json
{ "$schema": "https://raw.githubusercontent.com/josy1024/json-config-editor/v<version>/schema/appsettings.editor.schema.json" }
```

Ohne Eintrag im Descriptor, also auch mit älteren Editoren, geht es über die Einstellungen von VS Code (`json.schemas` mit `fileMatch`).

Der Editor lädt das Schema nie selbst. Er bleibt offline und prüft weiter mit eigenem Code.

## Was das Schema prüft und was nicht

| Prüft das Schema | Prüft nur `--validate` |
|---|---|
| unbekannte Attribute, falscher Typ (`"min": "5"`) | gibt es den Key in der `appsettings.json`? |
| erlaubte Werte bei `type`, `pathKind`, `relativeTo` | passt `options` zum Feldtyp und zum Standardwert? |
| Form der Keys (`Abschnitt:Key`), `value` in `options` | doppelte Einträge, Widersprüche bei Favoriten |

`--validate` bleibt also Pflicht im Build der App.

## Damit es nicht veraltet

* **Test:** Jede Eigenschaft der Descriptor-Klassen steht im Schema und umgekehrt. Wer ein Attribut ergänzt und das Schema vergisst, bekommt einen roten Test. Ohne neues NuGet-Paket
* **CI:** beide Beispiele gegen das Schema prüfen (`Test-Json` in PowerShell)
* Beide Beispiele bekommen einen `$schema`-Eintrag

## Ausprobiert am 27.12.2026

Den Entwurf mit `Test-Json` geprüft:

* Das PraxisRecorder-Beispiel und die echten Descriptoren von PraxisRecorder und AudioSynth passen
* Die TestApp passt bis auf eine Stelle: Sie schreibt `readOnly`, die SPEC `readonly`. Der Editor nimmt beides, das Schema unterscheidet Groß und Klein
* Tippfehler, falscher Typ, unbekannter `type`, kaputter Key und `options` ohne `value` werden gemeldet

In VS Code selbst noch nicht ausprobiert.

## Offene Fragen an josy1024

1. **Bauen?** *Empfehlung: ja, klein und ohne Risiko für Anwender.*
2. **Nur `readonly` erlauben?** *Empfehlung: ja, wie in der SPEC, und die TestApp angleichen. Der Editor nimmt weiter beides.*
3. **Reservierte Attribute (`optionsFromGlob`, `provider`) aufnehmen?** *Empfehlung: nein, erst wenn sie gebaut sind.*

## Entwurf

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "title": "json-config-editor Descriptor (formatVersion 1)",
  "type": "object",
  "additionalProperties": false,
  "properties": {
    "$schema": { "type": "string" },
    "formatVersion": { "const": 1 },
    "app": {
      "type": "object",
      "additionalProperties": false,
      "properties": {
        "name": { "type": "string", "minLength": 1 },
        "title": { "type": "string" },
        "base": { "type": "string", "default": "appsettings.json" },
        "userFile": { "type": "string" },
        "machineFile": { "type": "string" }
      }
    },
    "favorites": {
      "type": "array",
      "uniqueItems": true,
      "items": { "$ref": "#/$defs/key" }
    },
    "sections": {
      "type": "object",
      "additionalProperties": { "$ref": "#/$defs/section" }
    },
    "fields": {
      "type": "object",
      "propertyNames": { "$ref": "#/$defs/key" },
      "additionalProperties": { "$ref": "#/$defs/field" }
    }
  },
  "$defs": {
    "key": { "type": "string", "pattern": "^[^:]+(:[^:]+)*$" },
    "section": {
      "type": "object",
      "additionalProperties": false,
      "properties": {
        "label": { "type": "string" },
        "order": { "type": "integer" },
        "icon": { "type": "string" },
        "description": { "type": "string" },
        "hidden": { "type": "boolean" }
      }
    },
    "field": {
      "type": "object",
      "additionalProperties": false,
      "properties": {
        "label": { "type": "string" },
        "description": { "type": "string" },
        "type": { "enum": ["bool", "int", "number", "string", "path"] },
        "readonly": { "type": "boolean" },
        "hidden": { "type": "boolean" },
        "advanced": { "type": "boolean" },
        "min": { "type": "number" },
        "max": { "type": "number" },
        "unit": { "type": "string" },
        "zeroMeans": { "type": "string" },
        "emptyMeans": { "type": "string" },
        "restartRequired": { "type": "boolean" },
        "pathKind": { "enum": ["file", "folder"] },
        "mustExist": { "type": "boolean" },
        "expandEnv": { "type": "boolean", "default": true },
        "relativeTo": { "const": "base" },
        "warnCloudFolder": { "type": "boolean" },
        "list": {
          "type": "object",
          "additionalProperties": false,
          "properties": {
            "reorder": { "type": "boolean", "default": true },
            "itemLabel": { "type": "string" },
            "itemDetail": {
              "type": "array",
              "items": { "type": "string" }
            }
          }
        },
        "options": {
          "type": "array",
          "minItems": 1,
          "items": { "$ref": "#/$defs/option" }
        }
      }
    },
    "option": {
      "if": { "type": "object" },
      "then": {
        "required": ["value"],
        "additionalProperties": false,
        "properties": {
          "value": { "type": ["string", "number", "boolean"] },
          "label": { "type": "string" },
          "description": { "type": "string" }
        }
      },
      "else": { "type": ["string", "number", "boolean"] }
    }
  }
}
```
