namespace JsonConfigEditor.Core;

/// <summary>Überträgt einen Eintrag aus dem Descriptor auf das Feld. Neue Attribute kommen hier dazu.</summary>
internal static class DescriptorApplier
{
    public static void Apply(ConfigField f, FieldDescriptor fd, List<string> warnings)
    {
        f.Label = fd.Label ?? f.Label;
        f.Description = fd.Description ?? f.Description;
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
        f.ReadOnly = fd.ReadOnly ?? f.ReadOnly;
        f.Hidden = fd.Hidden ?? f.Hidden;
        f.Advanced = fd.Advanced ?? f.Advanced;
        f.Min = fd.Min ?? f.Min;
        f.Max = fd.Max ?? f.Max;
        f.Unit = fd.Unit ?? f.Unit;
        f.ZeroMeans = fd.ZeroMeans ?? f.ZeroMeans;
        f.EmptyMeans = fd.EmptyMeans ?? f.EmptyMeans;
        f.RestartRequired = fd.RestartRequired ?? f.RestartRequired;
        f.MustExist = fd.MustExist ?? f.MustExist;
        f.ExpandEnv = fd.ExpandEnv ?? f.ExpandEnv;
        f.WarnCloudFolder = fd.WarnCloudFolder ?? f.WarnCloudFolder;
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
