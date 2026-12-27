using System.Reflection;

namespace JsonConfigEditor.Core;

/// <summary>
/// Überträgt einen Eintrag aus dem Descriptor auf das Feld. Ein einfaches Attribut braucht hier nichts: Gleicher Name und
/// gleicher Typ in <see cref="FieldDescriptor"/> und <see cref="ConfigField"/> reicht. Nur was mehr tut, steht in <see cref="Special"/>.
/// </summary>
internal static class DescriptorApplier
{
    /// <summary>Attribute mit eigener Regel weiter unten.</summary>
    internal static readonly string[] Special =
        [nameof(FieldDescriptor.Type), nameof(FieldDescriptor.PathKind), nameof(FieldDescriptor.RelativeTo), nameof(FieldDescriptor.Options), nameof(FieldDescriptor.List)];

    /// <summary>Einfache Attribute: Wert übernehmen, wenn er im Descriptor steht.</summary>
    internal static readonly IReadOnlyList<(PropertyInfo From, PropertyInfo To)> Simple =
    [
        .. from source in typeof(FieldDescriptor).GetProperties()
           where !Special.Contains(source.Name)
           let target = typeof(ConfigField).GetProperty(source.Name)
           where target is { CanWrite: true } && Plain(source.PropertyType) == Plain(target.PropertyType)
           select (source, target),
    ];

    private static Type Plain(Type type) => Nullable.GetUnderlyingType(type) ?? type;

    public static void Apply(ConfigField f, FieldDescriptor fd, List<string> warnings)
    {
        foreach (var (from, to) in Simple)
        {
            if (from.GetValue(fd) is { } value) to.SetValue(f, value);
        }
        if (fd.Type != null)
        {
            f.Kind = fd.Type.ToLowerInvariant() switch
            {
                "bool" or "boolean" => FieldKind.Bool,
                "int" or "integer" => FieldKind.Int,
                "number" or "double" => FieldKind.Number,
                "string" or "text" => FieldKind.String,
                "path" => FieldKind.Path,
                _ => Warn(warnings, f.Kind, $"Descriptor: {f.Key} hat unbekannten Typ \"{fd.Type}\"."),
            };
        }
        if (fd.PathKind != null)
        {
            f.PathKind = fd.PathKind.Equals("file", StringComparison.OrdinalIgnoreCase) ? PathKind.File : PathKind.Folder;
            if (f.Kind == FieldKind.String) f.Kind = FieldKind.Path;
        }
        if (fd.RelativeTo != null) f.RelativeToBase = fd.RelativeTo.Equals("base", StringComparison.OrdinalIgnoreCase);
        if (fd.Options is { } options)
        {
            if (f.Kind is FieldKind.Array or FieldKind.Object) warnings.Add($"Descriptor: {f.Key}.options gilt nicht für Listen und Objekte, ignoriert.");
            else
            {
                f.Options = ConfigOption.Parse(options, f, warnings);
                if (f.Options.Count == 0) warnings.Add($"Descriptor: {f.Key}.options hat keinen gültigen Eintrag, Feld bleibt ein normales Eingabefeld.");
            }
        }
        if (fd.List is { } list)
        {
            if (f.Kind != FieldKind.Array) warnings.Add($"Descriptor: {f.Key}.list gilt nur für Listen, ignoriert.");
            else
            {
                f.ListReorder = list.Reorder ?? f.ListReorder;
                f.ItemLabel = string.IsNullOrWhiteSpace(list.ItemLabel) ? f.ItemLabel : list.ItemLabel;
                if (list.ItemDetail != null) f.ItemDetail = list.ItemDetail.Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            }
        }

        if (fd.Extra is { Count: > 0 })
        {
            foreach (var name in fd.Extra.Keys)
            {
                warnings.Add(FieldDescriptor.Reserved.Contains(name, StringComparer.OrdinalIgnoreCase)
                    ? $"Descriptor: {f.Key}.{name} ist für später reserviert und wird noch ignoriert."
                    : $"Descriptor: {f.Key}.{name} ist unbekannt.");
            }
        }
    }

    private static FieldKind Warn(List<string> warnings, FieldKind keep, string message)
    {
        warnings.Add(message);
        return keep;
    }
}
