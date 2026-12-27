using System.Text.Json.Nodes;
using JsonConfigEditor.Core;

namespace JsonConfigEditor.Tests;

/// <summary>Speichern, neuer Versuch und Neuladen, wie es das Fenster benutzt, aber ohne Fenster.</summary>
public class SaveAndReloadTests
{
    private const string Base = """
        {
          "Live": { "Enabled": true, "Model": "base.bin" },
          "Output": { "RootPath": "", "HistoryCount": 10 }
        }
        """;

    /// <summary>Datei so offen halten, dass sie weder gelesen noch ersetzt werden kann.</summary>
    private static FileStream Lock(TempDir t) => new(t.User, FileMode.Open, FileAccess.Read, FileShare.None);

    private static FieldEdit Edit(ConfigDocument doc, string key, int maxRetries = FieldEdit.DefaultMaxRetries, int quickRetries = 0)
    {
        var edit = new FieldEdit(doc, doc.Find(key)!, maxRetries, quickRetries);
        edit.Load();
        return edit;
    }

    [Fact]
    public void Text_wird_erst_beim_Flush_gespeichert()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var edit = Edit(t.Load(), "Output:HistoryCount");

        Assert.True(edit.SetText("12"));
        Assert.True(edit.IsPending);
        Assert.False(edit.CanRefresh);
        Assert.Equal("{}", t.UserText);

        Assert.Equal(SaveOutcome.Saved, edit.Flush());
        Assert.True(edit.CanRefresh);
        Assert.Equal(12, (int)JsonNode.Parse(t.UserText)!["Output"]!["HistoryCount"]!);
        Assert.Equal(SaveOutcome.Nothing, edit.Flush());
    }

    [Fact]
    public void Ungueltiger_Text_wird_nicht_gespeichert()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var edit = Edit(t.Load(), "Output:HistoryCount");

        Assert.True(edit.SetText("12"));
        Assert.False(edit.SetText("12x"));
        Assert.NotNull(edit.Error);
        Assert.Equal(SaveOutcome.Nothing, edit.Flush());
        Assert.Equal("{}", t.UserText);
    }

    [Fact]
    public void Gesperrte_Datei_Wert_bleibt_und_kommt_beim_naechsten_Versuch_in_die_Datei()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var edit = Edit(t.Load(), "Live:Model");

        using (Lock(t))
        {
            edit.SetText("neu.bin");
            Assert.Equal(SaveOutcome.RetryLater, edit.Flush());
        }
        Assert.True(edit.HasUnsaved);
        Assert.False(edit.CanRefresh);
        Assert.Equal("neu.bin", (string?)edit.Unsaved);
        Assert.NotNull(edit.Error);

        Assert.Equal(SaveOutcome.Saved, edit.Retry());
        Assert.False(edit.HasUnsaved);
        Assert.Null(edit.Error);
        Assert.Equal("neu.bin", (string?)JsonNode.Parse(t.UserText)!["Live"]!["Model"]);
    }

    [Fact]
    public void Nach_zu_vielen_Versuchen_bleibt_der_Wert_und_Flush_probiert_es_nochmal()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var edit = Edit(t.Load(), "Live:Enabled", maxRetries: 2);

        using (Lock(t))
        {
            Assert.Equal(SaveOutcome.RetryLater, edit.Save(JsonValue.Create(false)));
            Assert.Equal(SaveOutcome.GaveUp, edit.Retry());
        }
        Assert.True(edit.HasUnsaved);
        Assert.Equal(SaveOutcome.Saved, edit.Flush());
        Assert.False((bool)JsonNode.Parse(t.UserText)!["Live"]!["Enabled"]!);
    }

    [Fact]
    public void Erst_schnelle_Versuche_ohne_Meldung_dann_alle_3_Sekunden()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var edit = Edit(t.Load(), "Live:Model", quickRetries: 2);

        using (Lock(t))
        {
            edit.SetText("neu.bin");
            Assert.Equal(SaveOutcome.RetryLater, edit.Flush());
            Assert.Equal((100.0, null), (edit.RetryDelay.TotalMilliseconds, edit.Error));
            Assert.True(edit.HasUnsaved);
            Assert.Equal(SaveOutcome.RetryLater, edit.Retry());
            Assert.Equal((200.0, null), (edit.RetryDelay.TotalMilliseconds, edit.Error));
            Assert.Equal(SaveOutcome.RetryLater, edit.Retry());
            Assert.Equal(3, edit.RetryDelay.TotalSeconds);
            Assert.NotNull(edit.Error);
        }
        Assert.Equal(SaveOutcome.Saved, edit.Retry());
    }

    /// <summary>Lesen geht, Ersetzen nicht: der lange Fall mit bis zu 10 Versuchen beim Umbenennen.</summary>
    [Fact]
    public void Automatisches_Speichern_wartet_nicht_auf_die_gesperrte_Datei()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var edit = Edit(t.Load(), "Live:Model", quickRetries: 5);
        using var hold = new FileStream(t.User, FileMode.Open, FileAccess.Read, FileShare.Read);

        edit.SetText("neu.bin");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(SaveOutcome.RetryLater, edit.Flush());
        Assert.True(sw.ElapsedMilliseconds < 500, $"{sw.ElapsedMilliseconds} ms"); // mit Warten mindestens 900 ms
    }

    [Fact]
    public void Beim_Schliessen_wird_auf_die_Datei_gewartet()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var edit = Edit(t.Load(), "Live:Model", quickRetries: 5);
        var hold = new FileStream(t.User, FileMode.Open, FileAccess.Read, FileShare.Read);

        edit.SetText("neu.bin");
        // eigener Thread: der Threadpool ist auf der CI manchmal so voll, dass die Freigabe zu spät käme
        var release = new Thread(() => { Thread.Sleep(150); hold.Dispose(); });
        release.Start();
        Assert.Equal(SaveOutcome.Saved, edit.Flush(wait: true));
        release.Join();
    }

    [Fact]
    public void Neue_Eingabe_hat_Vorrang_vor_dem_gemerkten_Wert()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var edit = Edit(t.Load(), "Live:Model");
        using (Lock(t))
        {
            edit.SetText("alt.bin");
            edit.Flush();
        }

        edit.SetText("neu.bin");
        Assert.Equal(SaveOutcome.Nothing, edit.Retry());
        Assert.Equal("{}", t.UserText);
        Assert.Equal(SaveOutcome.Saved, edit.Flush());
        Assert.False(edit.HasUnsaved);
        Assert.Equal("neu.bin", (string?)JsonNode.Parse(t.UserText)!["Live"]!["Model"]);
    }

    [Fact]
    public void Gesperrtes_Feld_wird_abgelehnt_ohne_neuen_Versuch()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}")
            .WithMachine("""{ "Locked": { "Live": { "Model": "it.bin" } } }""");
        var edit = Edit(t.Load(), "Live:Model");

        Assert.Equal(SaveOutcome.Rejected, edit.Save(JsonValue.Create("x")));
        Assert.False(edit.HasUnsaved);
        Assert.NotNull(edit.Error);
        Assert.Equal("{}", t.UserText);
    }

    [Fact]
    public void Eigenes_Speichern_laedt_nicht_neu_fremdes_schon()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var doc = t.Load();
        using var sync = new UserFileSync(doc);

        ConfigWriter.Set(doc, "Live:Enabled", JsonValue.Create(false));
        Assert.Equal(ReloadOutcome.Unchanged, sync.Reload().Outcome);

        t.WithUser("""{ "Live": { "Model": "app.bin" } }""");
        Assert.Equal(ReloadOutcome.Reloaded, sync.Reload().Outcome);
        Assert.Equal("app.bin", doc.Find("Live:Model")!.StringValue);
        Assert.Equal(ReloadOutcome.Unchanged, sync.Reload().Outcome);
    }

    [Fact]
    public void App_schreibt_kurz_vor_dem_eigenen_Speichern_dann_wird_neu_geladen()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var doc = t.Load();
        using var sync = new UserFileSync(doc);

        t.WithUser("""{ "Live": { "Model": "app.bin" } }""");
        ConfigWriter.Set(doc, "Output:HistoryCount", JsonValue.Create(5));

        Assert.Equal(ReloadOutcome.Reloaded, sync.Reload().Outcome);
        Assert.Equal("app.bin", doc.Find("Live:Model")!.StringValue);
    }

    [Fact]
    public void Kaputt_repariert_neue_Keys_und_gesperrt()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var doc = t.Load();
        using var sync = new UserFileSync(doc);

        t.WithUser("{ kaputt");
        Assert.Equal(ReloadOutcome.Broken, sync.Reload().Outcome);
        t.WithUser("""{ "Live": { "Enabled": false } }""");
        Assert.Equal(ReloadOutcome.Repaired, sync.Reload().Outcome);
        t.WithUser("""{ "Neu": { "Key": 1 } }""");
        Assert.Equal(ReloadOutcome.ReloadedWithNewKeys, sync.Reload().Outcome);

        using (Lock(t))
        {
            var r = sync.Reload();
            Assert.Equal(ReloadOutcome.Failed, r.Outcome);
            Assert.False(r.DocumentChanged);
            Assert.NotNull(r.Error);
        }
    }

    [Fact]
    public void Neuladen_bringt_neue_Hinweise_und_nimmt_behobene_weg()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}");
        var doc = t.Load();
        Assert.Empty(doc.Warnings);

        t.WithUser("""{ "_hinweis": "oben", "Live": 5, "Output": { "_hinweis": "beim Abschnitt" } }""");
        doc.Reload();
        Assert.Contains("Live", Assert.Single(doc.Warnings));
        Assert.Equal("oben", doc.RootHint);
        Assert.Equal("beim Abschnitt", doc.FindSection("Output")!.Hint);

        t.WithUser("{}");
        doc.Reload();
        Assert.Empty(doc.Warnings);
        Assert.Null(doc.RootHint);
        Assert.Null(doc.FindSection("Output")!.Hint);
    }

    [Fact]
    public void Neuladen_behaelt_Hinweise_zum_Descriptor_ohne_sie_zu_verdoppeln()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}")
            .WithDescriptor("""{ "sections": { "Weg": {} }, "favorites": ["Gibts:Nicht"], "fields": { "Live:Model": { "type": "quatsch" }, "Neu:Feld": {} } }""");
        var doc = t.Load();
        var before = doc.Warnings.ToList();
        Assert.Equal(4, before.Count);

        doc.Reload();

        Assert.Equal(before, doc.Warnings);
    }

    [Fact]
    public void Neuladen_zeigt_genau_die_Hinweise_wie_neues_Oeffnen()
    {
        using var t = new TempDir().WithBase(Base).WithUser("{}").WithDescriptor("""{ "favorites": ["Live:Model"], "fields": { "Neu:Feld": {} } }""");
        var doc = t.Load();
        t.WithUser("""{ "Live": 5, "_jsonConfigEditor": { "favorites": ["Gibts:Nicht"] } }""");
        t.WithMachine("{ kaputt");

        doc.Reload();

        Assert.Equal(t.Load().Warnings, doc.Warnings);
    }
}
