namespace JsonConfigEditor.Core;

/// <summary>Was die Liste zeigt: immer genau eines davon.</summary>
public enum FieldView { All, Changed, Favorites }

/// <summary>Welche Felder sind sichtbar? Reine Regel ohne UI. Favoriten gewinnen immer gegen hidden und advanced.</summary>
public sealed record FieldFilter(string Search, FieldView View, bool ShowAdvanced)
{
    /// <param name="listLabels">Zeilentexte einer Liste, die Suche findet auch die.</param>
    public bool IsVisible(ConfigField field, string sectionLabel, IEnumerable<string> listLabels) =>
        IsListed(field)
        && (ShowAdvanced || !IsHiddenAsAdvanced(field))
        && View switch
        {
            FieldView.Changed => field.IsChanged,
            FieldView.Favorites => field.IsFavorite,
            _ => true,
        }
        && (Search.Trim() is not { Length: > 0 } search || Matches(field, search, sectionLabel, listLabels));

    /// <summary>Gibt es das Feld für den Anwender überhaupt? Danach richten sich auch alle Zähler.</summary>
    public static bool IsListed(ConfigField field) => !field.Hidden || field.IsFavorite;

    /// <summary>Nur mit "Erweitert anzeigen" zu sehen.</summary>
    public static bool IsHiddenAsAdvanced(ConfigField field) => field.Advanced && !field.IsFavorite;

    public static bool Matches(ConfigField field, string search, string sectionLabel, IEnumerable<string> listLabels) =>
        Contains(field.Label, search)
        || field.Key.Contains(search, StringComparison.OrdinalIgnoreCase)
        || Contains(field.Description, search)
        || Contains(sectionLabel, search)
        || listLabels.Any(l => Contains(l, search))
        || field.Options.Any(o => Contains(o.Label, search) || Contains(o.ValueText, search) || Contains(o.Description, search));

    private static bool Contains(string? text, string search) =>
        text?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false;
}
