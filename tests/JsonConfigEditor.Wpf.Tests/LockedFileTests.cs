using System.Diagnostics;
using System.Windows.Threading;
using JsonConfigEditor.Core;
using JsonConfigEditor.Tests;
using JsonConfigEditor.Wpf.ViewModels;

namespace JsonConfigEditor.Wpf.Tests;

/// <summary>Gesperrte User-Datei: der Klick kommt sofort zurück, und danach klappt es von selbst.</summary>
public class LockedFileTests
{
    private const string Base = """{ "A": { "X": 1, "Y": 2, "List": ["a", "b", "c"] } }""";

    private static FileStream Lock(TempDir t) => new(t.User, FileMode.Open, FileAccess.Read, FileShare.None);

    /// <summary>Timer und Dispatcher laufen lassen, bis die Bedingung stimmt.</summary>
    private static void PumpUntil(Func<bool> condition, int seconds = 10)
    {
        var limit = Stopwatch.StartNew();
        while (!condition() && limit.Elapsed.TotalSeconds < seconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }
        Assert.True(condition(), $"nach {seconds} s nicht eingetreten");
    }

    private static FieldViewModel Field(EditorViewModel vm, string key) => vm.Sections.SelectMany(s => s.Fields).First(f => f.Key == key);

    [Fact]
    public void Zuruecksetzen()
    {
        using var t = new TempDir().WithBase(Base).WithUser("""{ "A": { "X": 5 } }""");
        using var vm = new EditorViewModel(t.Options);
        var field = Field(vm, "A:X");
        using (Lock(t))
        {
            field.ResetCommand.Execute(null);
            Assert.False(field.HasError);
            Assert.Equal("5", field.Text);
        }
        PumpUntil(() => field.Text == "1");
        Assert.False(field.IsChanged);
        Assert.DoesNotContain("X", t.UserText);
    }

    [Fact]
    public void Zuruecksetzen_wer_danach_tippt_gewinnt()
    {
        using var t = new TempDir().WithBase(Base).WithUser("""{ "A": { "X": 5 } }""");
        using var vm = new EditorViewModel(t.Options);
        var field = Field(vm, "A:X");
        using (Lock(t))
        {
            field.ResetCommand.Execute(null);
            field.Text = "7";
        }
        field.FlushPending();
        PumpUntil(() => t.UserText.Contains('7'));
        PumpUntil(() => !field.HasUnsaved);
        Assert.Equal("7", field.Text);
        Assert.Equal("7", field.Field.UserValue!.ToJsonString());
    }

    [Fact]
    public void Liste_verschieben()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        using var vm = new EditorViewModel(t.Options);
        var field = Field(vm, "A:List");
        using (Lock(t))
        {
            field.ListField.Items[0].DownCommand.Execute(null);
            Assert.False(field.HasError);
            Assert.False(field.ListField.Items[0].CanDown); // solange es läuft, kein zweiter Klick auf eine alte Zeile
        }
        PumpUntil(() => field.ListField.Items[0].Label == "b");
        Assert.Equal(["b", "a", "c"], field.ListField.Items.Select(i => i.Label));
        Assert.Equal(1, field.ListField.SelectedIndex);
        Assert.True(field.ListField.Items[0].CanDown);
    }

    [Fact]
    public void Zwei_Favoriten_hintereinander()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        using var vm = new EditorViewModel(t.Options);
        using (Lock(t))
        {
            Field(vm, "A:X").ToggleFavoriteCommand.Execute(null);
            Field(vm, "A:Y").ToggleFavoriteCommand.Execute(null);
            Assert.Null(vm.InfoMessage);
        }
        PumpUntil(() => vm.FavoriteCount == 2);
        Assert.Equal(["A:X", "A:Y"], vm.Favorites.Select(f => f.Key));
    }

    [Fact]
    public void Neuladen()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        using var vm = new EditorViewModel(t.Options);
        t.WithUser("""{ "A": { "X": 9 } }""");
        using (Lock(t))
        {
            vm.ReloadCommand.Execute(null);
            Assert.Null(vm.InfoMessage);
            Assert.False(vm.HasUserFileError);
        }
        PumpUntil(() => Field(vm, "A:X").Text == "9");
    }

    [Fact]
    public void Bleibt_sie_gesperrt_kommt_die_Meldung()
    {
        using var t = new TempDir().WithBase(Base).WithUser("""{ "A": { "X": 5 } }""");
        using var vm = new EditorViewModel(t.Options);
        var field = Field(vm, "A:X");
        using (Lock(t))
        {
            field.ResetCommand.Execute(null);
            field.ResetCommand.Execute(null);
            PumpUntil(() => field.HasError);
            Assert.StartsWith("Nicht zurückgesetzt: ", field.Error);
            Field(vm, "A:Y").ToggleFavoriteCommand.Execute(null);
            PumpUntil(() => vm.InfoMessage?.StartsWith("Favorit nicht gespeichert: ") == true);
        }
        Assert.Contains("5", t.UserText);
        Assert.False(field.HasUnsaved);
    }

    [Fact]
    public void Schliessen_holt_Wartendes_nach_oder_meldet_es()
    {
        using var t = new TempDir().WithBase(Base).WithUser("""{ "A": { "X": 5 } }""");
        using var vm = new EditorViewModel(t.Options);
        var field = Field(vm, "A:X");
        using (Lock(t))
        {
            field.ResetCommand.Execute(null);
            Field(vm, "A:Y").ToggleFavoriteCommand.Execute(null);
            vm.FlushAll();
            Assert.Equal([field], vm.UnsavedFields); // Fenster fragt nach
        }
        vm.FlushAll();
        Assert.Empty(vm.UnsavedFields);
        Assert.DoesNotContain("\"X\"", t.UserText);
        Assert.Equal(["A:Y"], vm.Favorites.Select(f => f.Key));
    }
}
