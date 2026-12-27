using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using JsonConfigEditor.Core;
using JsonConfigEditor.Tests;

namespace JsonConfigEditor.Wpf.Tests;

/// <summary>
/// Baut die Oberfläche ohne Fenster auf. Ein Tippfehler in einer Bindung ist sonst weder beim Bauen
/// noch im Log zu sehen, das Bedienelement bleibt einfach leer.
/// </summary>
public class BindingTests
{
    private sealed class Collector : TraceListener
    {
        public List<string> Lines { get; } = [];
        public override void Write(string? message) { }
        public override void WriteLine(string? message) => Lines.Add(message ?? "");
    }

    private static void OnUiThread(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) ExceptionDispatchInfo.Throw(error);
    }

    private static IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t) yield return t;
            foreach (var x in Find<T>(child)) yield return x;
        }
    }

    [Fact]
    public void Karten_haben_keine_kaputten_Bindungen() => OnUiThread(() =>
    {
        using var t = new TempDir()
            .WithBase("""{ "A": { "Mode": "mic", "On": true, "Count": 0, "Name": "x", "Folder": "C:\\Windows", "List": ["a", "b"] } }""")
            .WithDescriptor("""{ "fields": { "A:Mode": { "options": ["mic", "mix"] }, "A:Count": { "unit": "s", "zeroMeans": "aus" } } }""")
            .WithUser("""{ "A": { "Mode": "quatsch", "Count": 3 } }""");

        PresentationTraceSources.Refresh();
        var errors = new Collector();
        var source = PresentationTraceSources.DataBindingSource;
        source.Switch.Level = SourceLevels.Error;
        source.Listeners.Add(errors);
        try
        {
            var view = new ConfigEditorView(t.Options);
            view.Measure(new Size(1100, 1600));
            view.Arrange(new Rect(0, 0, 1100, 1600));
            view.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            // die Teile der Karte sind wirklich da, sonst wäre "keine Fehler" nichts wert
            Assert.Contains(Find<ComboBox>(view), c => c.Items.Count == 3); // ⚠ quatsch, mic, mix
            Assert.Contains(Find<ListBox>(view), l => l.Items.Count == 2 && l.Items[0] is ViewModels.ListItemViewModel);
            Assert.Contains(Find<TextBox>(view), b => b.Text == @"C:\Windows");
            Assert.Contains(Find<TextBlock>(view), b => b.Text == "2 Einträge");
            Assert.Empty(errors.Lines);
            view.Dispose();
        }
        finally { source.Listeners.Remove(errors); }
    });
}
