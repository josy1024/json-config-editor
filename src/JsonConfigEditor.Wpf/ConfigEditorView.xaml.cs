using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using JsonConfigEditor.Core;
using JsonConfigEditor.Wpf.ViewModels;

namespace JsonConfigEditor.Wpf;

/// <summary>
/// Der Editor als UserControl zum Einbetten. Bringt sein Fluent-Theme selbst mit,
/// wenn das Host-Fenster keins hat.
/// </summary>
public partial class ConfigEditorView : UserControl, IDisposable
{
    private const string FluentDictionary = "pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml";
    private const double NavActivationOffset = 56;
    private bool _scrolledInitially;
    private bool _syncingNavFromScroll;

    public ConfigEditorView(ConfigEditorOptions options) : this(new EditorViewModel(options)) { }

    public ConfigEditorView(EditorViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        viewModel.Saved += (s, e) => Saved?.Invoke(this, e);
        Loaded += OnLoaded;
    }

    public EditorViewModel ViewModel { get; }

    /// <summary>Nach jedem gespeicherten Wert.</summary>
    public event EventHandler<SavedEventArgs>? Saved;

    /// <summary>Zum Abschnitt springen (Name oder Label).</summary>
    public void ShowSection(string? name)
    {
        var section = ViewModel.RevealSection(name);
        if (section == null) return;
        Nav.SelectedItem = ViewModel.NavItems.FirstOrDefault(n => n.Target == section);
    }

    /// <summary>
    /// Sprung von außen: mit Suchtext filtern und das gemeinte Feld zeigen, sonst nur zum Abschnitt.
    /// Der Fokus bleibt im Suchfeld: Esc löscht die Suche, und kein Tastendruck ändert aus Versehen einen Wert.
    /// </summary>
    public void JumpTo(string? section, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            if (section != null) ShowSection(section);
            return;
        }
        var field = ViewModel.JumpToSearch(search, section);
        Search.Focus();
        Search.CaretIndex = Search.Text.Length;
        UpdateLayout();
        if (field != null && FindCard(field) is { } card) ScrollTo(card);
        else if (ViewModel.FindSection(section) is { IsVisible: true } s
                 && SectionList.ItemContainerGenerator.ContainerFromItem(s) is FrameworkElement el) ScrollTo(el);
        else Scroller.ScrollToTop();
    }

    private FrameworkElement? FindCard(FieldViewModel field)
    {
        var section = ViewModel.Sections.FirstOrDefault(s => s.Fields.Contains(field));
        return section != null && SectionList.ItemContainerGenerator.ContainerFromItem(section) is { } container
            ? FindCard(container, field)
            : null;
    }

    private static Border? FindCard(DependencyObject parent, FieldViewModel field)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Border b && ReferenceEquals(b.DataContext, field)) return b;
            if (FindCard(child, field) is { } found) return found;
        }
        return null;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Host ohne Fluent-Theme: Farben fehlen, dann selbst einbinden
        if (TryFindResource("AccentFillColorDefaultBrush") == null)
        {
            try { Resources.MergedDictionaries.Insert(0, new ResourceDictionary { Source = new Uri(FluentDictionary) }); }
            catch (Exception) { /* dann eben Standard-WPF-Optik */ }
        }
        if (!_scrolledInitially)
        {
            _scrolledInitially = true;
            var o = ViewModel.Options;
            if (o.InitialSection != null || !string.IsNullOrWhiteSpace(o.InitialSearch))
                Dispatcher.BeginInvoke(() => JumpTo(o.InitialSection, o.InitialSearch), System.Windows.Threading.DispatcherPriority.Loaded);
            else Search.Focus();
        }
    }

    private void OnNavSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingNavFromScroll) return;
        if (Nav.SelectedItem is not NavItem item) return;
        if (item.Target is not SectionViewModel section) return;

        // Filter-Chip gilt evtl. für einen anderen Abschnitt: dann auf "Alle", sonst ist das Ziel unsichtbar
        var chip = ViewModel.Chips.FirstOrDefault(c => c.IsSelected);
        if (chip?.Section != null && chip.Section != section) ViewModel.Chips[0].IsSelected = true;
        UpdateLayout();
        if (SectionList.ItemContainerGenerator.ContainerFromItem(section) is FrameworkElement el)
        {
            ScrollTo(el);
            PlaySectionMotion(el);
        }
    }

    private void OnScrollerScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (Scroller.ViewportHeight <= 0) return;

        SectionViewModel? activeSection = null;
        SectionViewModel? firstVisibleSection = null;
        SectionViewModel? lastVisibleSection = null;
        foreach (var section in ViewModel.Sections.Where(s => s.IsVisible))
        {
            if (SectionList.ItemContainerGenerator.ContainerFromItem(section) is not FrameworkElement element ||
                element.Visibility != Visibility.Visible)
                continue;

            firstVisibleSection ??= section;
            lastVisibleSection = section;
            var top = GetTopInScroller(element);
            if (top is <= NavActivationOffset) activeSection = section;
        }

        if (Scroller.ScrollableHeight > 0 && Scroller.VerticalOffset >= Scroller.ScrollableHeight - 1)
            activeSection = lastVisibleSection;

        object? target = activeSection ?? firstVisibleSection;
        var navItem = ViewModel.NavItems.FirstOrDefault(n => Equals(n.Target, target));
        if (navItem == null || ReferenceEquals(Nav.SelectedItem, navItem)) return;

        _syncingNavFromScroll = true;
        try { Nav.SelectedItem = navItem; }
        finally { _syncingNavFromScroll = false; }
    }

    private double? GetTopInScroller(FrameworkElement element)
    {
        try { return element.TransformToAncestor(Scroller).Transform(new Point(0, 0)).Y; }
        catch (InvalidOperationException) { return null; }
    }

    private static void PlaySectionMotion(FrameworkElement element)
    {
        var transform = new TranslateTransform();
        element.RenderTransform = transform;
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }

    private void ScrollTo(FrameworkElement element)
    {
        if (element.Visibility != Visibility.Visible) return;
        try
        {
            var pos = element.TransformToAncestor(CardsPanel).Transform(new Point(0, 0));
            Scroller.ScrollToVerticalOffset(Math.Max(0, pos.Y - 4));
        }
        catch (InvalidOperationException) { element.BringIntoView(); }
    }

    private void OnScrollerSizeChanged(object sender, SizeChangedEventArgs e) =>
        ViewModel.Columns = e.NewSize.Width >= 860 ? 2 : 1;

    private void OnFieldLostFocus(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FieldViewModel f) f.FlushPending();
    }

    private void OnFieldKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if ((sender as FrameworkElement)?.DataContext is FieldViewModel f) f.FlushPending();
        e.Handled = true;
    }

    /// <summary>Liste: Alt+↑ / Alt+↓ verschiebt die ausgewählte Zeile, der Fokus bleibt auf ihr.</summary>
    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not ListBox list) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (Keyboard.Modifiers != ModifierKeys.Alt || key is not (Key.Up or Key.Down)) return;
        e.Handled = true;
        var row = list.SelectedItem as ListItemViewModel
                  ?? (Keyboard.FocusedElement as FrameworkElement)?.DataContext as ListItemViewModel;
        FollowMovedRow(list);
        row?.Move(key == Key.Up ? -1 : +1);
    }

    /// <summary>▲ ▼ geklickt: Fokus auf die verschobene Zeile, damit es mit der Tastatur weitergeht.</summary>
    private void OnListButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ListBox list) return;
        FollowMovedRow(list);
        FocusSelectedRow(list);
    }

    /// <summary>Mausrad über der Liste: die Seite scrollt weiter, die Liste schluckt es nicht.</summary>
    private void OnListMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        Scroller.ScrollToVerticalOffset(Scroller.VerticalOffset - e.Delta);
    }

    /// <summary>Bei gesperrter Datei klappt das Verschieben erst etwas später, der Fokus geht dann mit.</summary>
    private void FollowMovedRow(ListBox list)
    {
        if (list.DataContext is FieldViewModel f) f.ListField.Moved = () => FocusSelectedRow(list);
    }

    private void FocusSelectedRow(ListBox list) =>
        Dispatcher.BeginInvoke(() =>
        {
            if (list.SelectedIndex < 0) return;
            list.UpdateLayout();
            (list.ItemContainerGenerator.ContainerFromIndex(list.SelectedIndex) as ListBoxItem)?.Focus();
        }, System.Windows.Threading.DispatcherPriority.Loaded);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // F3 = Debug-Infos, Esc schließt sie
        if (e.Key == Key.F3)
        {
            ViewModel.ShowDebug = !ViewModel.ShowDebug;
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && ViewModel.ShowDebug)
        {
            ViewModel.ShowDebug = false;
            e.Handled = true;
        }
        // Strg+F = Suche, Esc in der Suche = leeren
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Search.Focus();
            Search.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Search.IsKeyboardFocusWithin && ViewModel.HasSearch)
        {
            ViewModel.SearchText = "";
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    public void Dispose()
    {
        ViewModel.FlushAll();
        ViewModel.Dispose();
    }

    internal static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t) return t;
            if (FindChild<T>(child) is { } found) return found;
        }
        return null;
    }
}
