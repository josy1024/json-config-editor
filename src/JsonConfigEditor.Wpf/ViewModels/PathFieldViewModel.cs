using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Threading;
using JsonConfigEditor.Core;
using Microsoft.Win32;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Pfad einer Karte: prüfen, durchsuchen, Ordner öffnen, kopieren.</summary>
public sealed class PathFieldViewModel : ObservableObject
{
    private readonly ConfigField _field;
    private readonly IFieldHost _host;
    private readonly Func<string> _text;
    private readonly Action<string> _browsed;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private PathCheckResult? _check;
    private int _run;

    /// <param name="text">Was gerade im Textfeld steht.</param>
    /// <param name="browsed">Der User hat im Dialog einen Pfad gewählt.</param>
    internal PathFieldViewModel(ConfigField field, IFieldHost host, Func<string> text, Action<string> browsed)
    {
        _field = field;
        _host = host;
        _text = text;
        _browsed = browsed;
        BrowseCommand = new RelayCommand(Browse, () => _field.IsEditable && !_host.IsReadOnly);
        OpenFolderCommand = new RelayCommand(OpenFolder, () => ResolvedPath != null);
        CopyPathCommand = new RelayCommand(CopyPath, () => ResolvedPath != null);
    }

    private bool IsPath => _field.Kind == FieldKind.Path && !_field.HasOptions;

    public string? Status => _check?.Message;
    public bool HasStatus => _check != null && _check.Severity != PathSeverity.Info;
    public bool IsOk => _check?.Severity == PathSeverity.Ok;
    public bool IsWarning => _check?.Severity == PathSeverity.Warning;
    public bool IsError => _check?.Severity == PathSeverity.Error;
    /// <summary>Aufgelöster Pfad, nur wenn er anders aussieht als der Text.</summary>
    public string? ExpandedPath =>
        _check?.Expanded is { } e && !string.Equals(e, _text(), StringComparison.OrdinalIgnoreCase) ? e : null;

    /// <summary>Wirksamer Pfad (Umgebungsvariablen und relativ aufgelöst), null wenn leer.</summary>
    public string? ResolvedPath => !IsPath ? null
        : _check?.Expanded is { Length: > 0 } e ? e
        : string.IsNullOrWhiteSpace(_text()) ? null
        : Environment.ExpandEnvironmentVariables(_text().Trim());

    public string OpenFolderTooltip => _field.PathKind == PathKind.File ? "Ordner öffnen, Datei markieren" : "Ordner öffnen";

    public ICommand BrowseCommand { get; }
    /// <summary>Ordner im Explorer öffnen (bei Dateien: Ordner mit markierter Datei).</summary>
    public ICommand OpenFolderCommand { get; }
    public ICommand CopyPathCommand { get; }

    internal void Check()
    {
        if (!IsPath) return;
        var baseDir = Path.GetDirectoryName(_host.Document.Paths.BaseFile);
        var text = _text();
        var run = ++_run;
        // im Hintergrund: ein nicht erreichbarer Netzwerkpfad hält sonst das Fenster an
        var check = Task.Run(() =>
        {
            try { return PathChecker.Check(_field, text, baseDir); }
            catch (Exception ex)
            {
                Log.Error($"{_field.Key}: Pfad nicht geprüft", ex);
                return null;
            }
        });
        if (check.Wait(50)) // Normalfall lokal: sofort da, die Karte flackert nicht
        {
            Show(check.Result);
            return;
        }
        Show(null);
        check.ContinueWith(t => _dispatcher.BeginInvoke(() =>
        {
            if (run == _run) Show(t.Result); // sonst wurde inzwischen etwas anderes geprüft
        }), TaskScheduler.Default);
    }

    private void Show(PathCheckResult? result)
    {
        _check = result;
        OnAllChanged();
    }

    private void Browse()
    {
        var current = _check?.Expanded ?? Environment.ExpandEnvironmentVariables(_text());
        if (_field.PathKind == PathKind.Folder)
        {
            var dlg = new OpenFolderDialog { Title = _field.Label, Multiselect = false };
            if (Directory.Exists(current)) dlg.InitialDirectory = current;
            if (dlg.ShowDialog() == true) _browsed(dlg.FolderName);
        }
        else
        {
            var dlg = new OpenFileDialog { Title = _field.Label, CheckFileExists = _field.MustExist };
            var dir = Path.GetDirectoryName(current);
            if (dir != null && Directory.Exists(dir)) dlg.InitialDirectory = dir;
            if (dlg.ShowDialog() == true) _browsed(dlg.FileName);
        }
    }

    private void OpenFolder()
    {
        if (ResolvedPath is not { } path) return;
        try
        {
            if (_field.PathKind == PathKind.File && File.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
                return;
            }
            var wanted = _field.PathKind == PathKind.File || File.Exists(path) ? Path.GetDirectoryName(path) : path;
            // Ordner gibt's (noch) nicht: nächsten vorhandenen darüber öffnen
            var dir = wanted;
            while (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) dir = Path.GetDirectoryName(dir);
            if (string.IsNullOrEmpty(dir))
            {
                _host.Info($"{wanted} gibt's nicht.");
                return;
            }
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            if (!string.Equals(dir, wanted, StringComparison.OrdinalIgnoreCase))
                _host.Info($"{wanted} gibt's noch nicht, geöffnet: {dir}");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or ArgumentException or InvalidOperationException)
        {
            _host.Info("Ordner nicht zu öffnen: " + ex.Message);
        }
    }

    private void CopyPath()
    {
        if (ResolvedPath is not { } path) return;
        try
        {
            System.Windows.Clipboard.SetText(path);
            _host.Info("Pfad kopiert: " + path);
        }
        catch (System.Runtime.InteropServices.ExternalException ex) { _host.Info("Zwischenablage gerade belegt: " + ex.Message); }
    }
}
