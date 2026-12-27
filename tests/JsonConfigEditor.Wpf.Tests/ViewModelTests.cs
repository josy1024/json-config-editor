using JsonConfigEditor.Core;
using JsonConfigEditor.Tests;
using JsonConfigEditor.Wpf.ViewModels;

namespace JsonConfigEditor.Wpf.Tests;

/// <summary>Editor und Karte ohne Fenster.</summary>
public class ViewModelTests
{
    private const string Base = """
        {
          "Audio": { "Mode": "mic", "Gain": 1 },
          "Output": { "RootPath": "", "Secret": "x", "Expert": 3 }
        }
        """;

    private const string Descriptor = """
        {
          "favorites": ["Audio:Mode"],
          "fields": {
            "Output:Secret": { "hidden": true },
            "Output:Expert": { "advanced": true }
          }
        }
        """;

    private static TempDir Dir(string user = "{}") => new TempDir().WithBase(Base).WithDescriptor(Descriptor).WithUser(user);

    private static List<string> Visible(EditorViewModel vm) =>
        vm.Sections.SelectMany(s => s.Fields).Where(f => f.IsVisible).Select(f => f.Key).ToList();

    [Fact]
    public void Filter_und_Zaehler_passen_zusammen()
    {
        using var t = Dir("""{ "Audio": { "Gain": 7 } }""");
        using var vm = new EditorViewModel(t.Options);

        Assert.Equal(["Audio:Mode", "Audio:Gain", "Output:RootPath"], Visible(vm));
        Assert.Equal(4, vm.TotalCount); // ohne Secret
        Assert.True(vm.HasAdvanced);

        vm.ShowAdvanced = true;
        Assert.Contains("Output:Expert", Visible(vm));
        Assert.DoesNotContain("Output:Secret", Visible(vm));

        vm.ShowChangedOnly = true;
        Assert.Equal(["Audio:Gain"], Visible(vm));
        Assert.Equal(["Audio"], vm.NavItems.Select(n => n.Label));
    }

    [Fact]
    public void Es_ist_immer_genau_eine_Ansicht_gewaehlt()
    {
        using var t = Dir();
        using var vm = new EditorViewModel(t.Options);
        (bool, bool, bool) State() => (vm.ShowAll, vm.ShowChangedOnly, vm.ShowFavoritesOnly);

        Assert.Equal((true, false, false), State());
        vm.ShowChangedOnly = true;
        Assert.Equal((false, true, false), State());
        vm.ShowFavoritesOnly = true;
        Assert.Equal((false, false, true), State());
        vm.ShowChangedOnly = false; // war nicht gewählt: ändert nichts
        Assert.Equal((false, false, true), State());
        vm.ShowFavoritesOnly = false;
        Assert.Equal((true, false, false), State());
        vm.ShowAll = false; // allein nicht abwählbar
        Assert.Equal((true, false, false), State());
    }

    [Fact]
    public void Sprung_raeumt_Filter_weg_und_zeigt_erweitertes_Feld()
    {
        using var t = Dir();
        using var vm = new EditorViewModel(t.Options);
        vm.ShowFavoritesOnly = true;

        var hit = vm.JumpToSearch("Output:Expert", null);

        Assert.Equal("Output:Expert", hit?.Key);
        Assert.True(hit!.IsJumpTarget);
        Assert.True(vm.ShowAll);
        Assert.Equal(["Output:Expert"], Visible(vm));
    }

    [Fact]
    public void Kaputte_Datei_sichern_startet_mit_Standardwerten()
    {
        using var t = Dir("{ kaputt");
        using var vm = new EditorViewModel(t.Options);
        Assert.True(vm.HasUserFileError);

        vm.BackupBrokenCommand.Execute(null);

        Assert.False(vm.HasUserFileError);
        Assert.StartsWith("Sicherung angelegt", vm.InfoMessage);
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(t.User)!, "*kaputt*"));
    }

    [Fact]
    public void Ladefehler_Befehle_tun_nichts()
    {
        using var t = new TempDir();
        using var vm = new EditorViewModel(t.Options);
        Assert.True(vm.HasLoadError);
        vm.OpenUserFile();
        vm.OpenUserFolderCommand.Execute(null);
        vm.BackupBrokenCommand.Execute(null);
        Assert.Null(vm.InfoMessage);
    }

    // ---------------------------------------------------------------- Karte allein, ohne Editor

    private sealed class FakeHost(ConfigDocument document) : IFieldHost
    {
        public ConfigDocument Document { get; } = document;
        public bool IsReadOnly { get; init; }
        public List<string> Saved { get; } = [];
        public int Reloads { get; private set; }
        public string SectionLabel(string name) => name;
        public void ToggleFavorite(FieldViewModel field) { }
        public void OpenUserFile() { }
        public void OnFieldSaved(FieldViewModel field) => Saved.Add(field.Key);
        public void ReloadNow() => Reloads++;
        public void Info(string message) { }
    }

    [Fact]
    public void Karte_speichert_und_setzt_zurueck()
    {
        using var t = Dir();
        var host = new FakeHost(t.Load());
        var field = new FieldViewModel(host.Document.Find("Audio:Gain")!, host);

        field.Text = "5";
        Assert.Empty(host.Saved); // erst nach der Pause oder beim Verlassen
        field.FlushPending();
        Assert.Equal(["Audio:Gain"], host.Saved);
        Assert.True(field.IsChanged);
        Assert.Contains("5", t.UserText);

        field.ResetCommand.Execute(null);
        Assert.Equal("1", field.Text);
        Assert.False(field.IsChanged);
    }

    [Fact]
    public void Karte_zeigt_Fehler_und_speichert_nicht()
    {
        using var t = Dir();
        var host = new FakeHost(t.Load());
        var field = new FieldViewModel(host.Document.Find("Audio:Gain")!, host);

        field.Text = "abc";
        field.FlushPending();

        Assert.True(field.HasError);
        Assert.Empty(host.Saved);
        Assert.Equal("{}", t.UserText);
    }

    [Fact]
    public void Karte_im_Nur_Lesen_Modus_ist_gesperrt()
    {
        using var t = Dir();
        var host = new FakeHost(t.Load()) { IsReadOnly = true };
        var field = new FieldViewModel(host.Document.Find("Audio:Gain")!, host);
        Assert.False(field.CanEdit);
        Assert.True(field.ShowLock);
        field.Text = "5";
        field.FlushPending();
        Assert.Equal("{}", t.UserText);
    }

    [Fact]
    public void Aenderung_von_aussen_zeigt_neue_Hinweise()
    {
        using var t = Dir();
        using var vm = new EditorViewModel(t.Options);
        var section = vm.FindSection("Output")!;
        var raised = new HashSet<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        section.PropertyChanged += (_, e) => raised.Add("Output." + e.PropertyName);
        var before = vm.Warnings;

        t.WithUser("""{ "_hinweis": "oben", "Audio": 5, "Output": { "_hinweis": "beim Abschnitt" } }""");
        vm.ReloadCommand.Execute(null);

        Assert.True(vm.HasWarnings);
        Assert.NotSame(before, vm.Warnings); // sonst zeichnet WPF die Liste nicht neu
        Assert.Equal("oben", vm.RootHint);
        Assert.Equal("beim Abschnitt", section.Hint);
        Assert.Superset(new HashSet<string?> { "Warnings", "HasWarnings", "WarningsTitle", "RootHint", "HasRootHint", "Output.Hint", "Output.HasHint" }, raised);
    }
}
