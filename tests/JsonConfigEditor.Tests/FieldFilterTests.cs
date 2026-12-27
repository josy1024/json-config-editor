using JsonConfigEditor.Core;

namespace JsonConfigEditor.Tests;

/// <summary>Welche Karten sind zu sehen? Dieselbe Regel gilt für Liste, Zähler und Sprung.</summary>
public class FieldFilterTests
{
    private static ConfigField Field(bool hidden = false, bool advanced = false, bool favorite = false) => new()
    {
        Key = "Audio:Mode", Section = "Audio", Label = "Modus", Description = "Quelle der Aufnahme",
        Hidden = hidden, Advanced = advanced, IsFavorite = favorite,
    };

    private static bool Visible(ConfigField f, string search = "", FieldView view = FieldView.All, bool advanced = false, params string[] rows) =>
        new FieldFilter(search, view, advanced).IsVisible(f, "Ton", rows);

    [Theory]
    [InlineData(false, false, false, false, true)]
    [InlineData(true, false, false, true, false)] // hidden bleibt weg, auch mit "Erweitert"
    [InlineData(true, false, true, false, true)]  // Favorit gewinnt gegen hidden
    [InlineData(false, true, false, false, false)]
    [InlineData(false, true, false, true, true)]
    [InlineData(false, true, true, false, true)]  // Favorit gewinnt gegen advanced
    [InlineData(true, true, true, false, true)]
    public void Hidden_advanced_und_Favorit(bool hidden, bool advanced, bool favorite, bool showAdvanced, bool expected) =>
        Assert.Equal(expected, Visible(Field(hidden, advanced, favorite), advanced: showAdvanced));

    [Theory]
    [InlineData("modus", true)]
    [InlineData("audio:mode", true)]
    [InlineData("aufnahme", true)]
    [InlineData("ton", true)]
    [InlineData("  modus ", true)]
    [InlineData("   ", true)]
    [InlineData("headset", true)] // Zeile einer Liste
    [InlineData("gibtsnicht", false)]
    public void Suche(string search, bool expected) =>
        Assert.Equal(expected, Visible(Field(), search, rows: "USB Headset"));

    [Fact]
    public void Suche_findet_Auswahl()
    {
        var f = Field();
        f.Options = [new ConfigOption(System.Text.Json.Nodes.JsonValue.Create("mic")!, "Nur Mikrofon", "ohne Lautsprecher")];
        Assert.True(Visible(f, "mikrofon"));
        Assert.True(Visible(f, "mic"));
        Assert.True(Visible(f, "lautsprecher"));
    }

    [Fact]
    public void Ansicht_Favoriten_und_Geaendert()
    {
        Assert.False(Visible(Field(), view: FieldView.Favorites));
        Assert.True(Visible(Field(favorite: true), view: FieldView.Favorites));

        using var t = new TempDir().WithBase("""{ "A": 1, "B": 2 }""").WithUser("""{ "A": 5 }""");
        var doc = t.Load();
        Assert.True(Visible(doc.Find("A")!, view: FieldView.Changed));
        Assert.False(Visible(doc.Find("B")!, view: FieldView.Changed));
    }
}
