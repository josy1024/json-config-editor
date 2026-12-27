namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Nav-Eintrag links für einen Abschnitt.</summary>
public sealed record NavItem(string Label, string Glyph, object Target)
{
    /// <summary>Screenreader (UI Automation) lesen den Namen eines Listeneintrags aus ToString: nur das Label.</summary>
    public override string ToString() => Label;
}
