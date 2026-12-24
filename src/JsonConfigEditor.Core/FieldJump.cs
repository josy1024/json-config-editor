namespace JsonConfigEditor.Core;

/// <summary>Welches Feld ist nach <c>--search</c> gemeint? Reine Regel ohne UI.</summary>
public static class FieldJump
{
    /// <summary>
    /// Zielfeld aus allen Treffern der Suche: Label oder Key genau gleich (der Abschnitt aus <c>--section</c> gewinnt),
    /// sonst der einzige Treffer, sonst null.
    /// </summary>
    /// <param name="hits">Alle Treffer, auch gerade ausgeblendete (erweiterte).</param>
    /// <param name="section">Name des gewünschten Abschnitts oder null.</param>
    public static ConfigField? Pick(IReadOnlyList<ConfigField> hits, string search, string? section)
    {
        search = search.Trim();
        var exact = hits.Where(f => Same(f.Label, search) || Same(f.Key, search)).ToList();
        var inSection = exact.Where(f => section != null && Same(f.Section, section)).ToList();
        if (inSection.Count > 0) return inSection[0];
        // gleicher Name in mehreren Abschnitten und keiner davon gewünscht: nicht raten
        if (exact.Count > 0) return exact.Count == 1 ? exact[0] : null;
        return hits.Count == 1 ? hits[0] : null;
    }

    /// <summary>"Erweitert anzeigen" nötig? Wenn das Ziel sonst versteckt wäre oder es nur erweiterte Treffer gibt.</summary>
    public static bool NeedsAdvanced(IReadOnlyList<ConfigField> hits, ConfigField? target) =>
        target != null ? IsHiddenAsAdvanced(target) : hits.Count > 0 && hits.All(IsHiddenAsAdvanced);

    /// <summary>Favoriten sind immer sichtbar, auch erweiterte.</summary>
    private static bool IsHiddenAsAdvanced(ConfigField f) => f.Advanced && !f.IsFavorite;

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
