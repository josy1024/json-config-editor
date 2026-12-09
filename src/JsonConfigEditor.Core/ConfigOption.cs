using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonConfigEditor.Core;

/// <summary>Ein Eintrag einer festen Auswahl (Descriptor <c>options</c>). Value wird so geschrieben, wie er im Descriptor steht.</summary>
public sealed record ConfigOption(JsonNode Value, string Label, string? Description)
{
    /// <summary>Technischer Wert als Text (für Tooltip und Hinweise).</summary>
    public string ValueText => Value is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : Value.ToJsonString();

    /// <summary>Passt <paramref name="v"/> zu diesem Eintrag? Texte ohne Groß/Klein, Zahlen nach Wert.</summary>
    public bool Matches(JsonNode? v)
    {
        if (v is JsonValue a && Value is JsonValue b
            && a.GetValueKind() == JsonValueKind.String && b.GetValueKind() == JsonValueKind.String)
            return string.Equals(a.GetValue<string>().Trim(), b.GetValue<string>().Trim(), StringComparison.OrdinalIgnoreCase);
        return JsonText.ValuesEqual(v, Value);
    }

    /// <summary>
    /// Descriptor-Liste lesen. Kurzform ("mic") oder Objekt ({ "value", "label", "description" }).
    /// Ungültige oder doppelte Einträge fallen mit Hinweis weg. Leeres Ergebnis = keine Auswahl.
    /// </summary>
    internal static List<ConfigOption> Parse(JsonArray items, ConfigField field, List<string> warnings)
    {
        var result = new List<ConfigOption>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            JsonNode? value;
            string? label = null, description = null;
            if (item is JsonObject o)
            {
                value = Get(o, "value");
                label = Get(o, "label") is JsonValue lv && lv.GetValueKind() == JsonValueKind.String ? lv.GetValue<string>() : null;
                description = Get(o, "description") is JsonValue dv && dv.GetValueKind() == JsonValueKind.String ? dv.GetValue<string>() : null;
            }
            else value = item;

            if (value is not JsonValue || value.GetValueKind() is JsonValueKind.Null || FieldValidator.Check(field, value) != null)
            {
                warnings.Add($"Descriptor: {field.Key}.options[{i}] passt nicht zum Feld ({Short(item)}), ignoriert.");
                continue;
            }
            if (result.Any(r => r.Matches(value)))
            {
                warnings.Add($"Descriptor: {field.Key}.options[{i}] ist doppelt ({Short(value)}), der erste gilt.");
                continue;
            }
            var option = new ConfigOption(value.DeepClone(), "", description);
            result.Add(option with { Label = string.IsNullOrWhiteSpace(label) ? option.ValueText : label });
        }
        return result;
    }

    private static JsonNode? Get(JsonObject o, string name)
    {
        foreach (var (k, v) in o)
            if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) return v;
        return null;
    }

    private static string Short(JsonNode? n)
    {
        var s = n?.ToJsonString() ?? "null";
        return s.Length > 40 ? s[..40] + "…" : s;
    }
}
