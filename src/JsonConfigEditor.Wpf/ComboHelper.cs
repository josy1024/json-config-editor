using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace JsonConfigEditor.Wpf;

/// <summary>
/// ComboBox-ItemTemplate: <c>OnlyInDropDown="True"</c> blendet das Element im geschlossenen Feld aus
/// (dort nur das Label), in der aufgeklappten Liste bleibt es sichtbar.
/// </summary>
public static class ComboHelper
{
    public static readonly DependencyProperty OnlyInDropDownProperty = DependencyProperty.RegisterAttached(
        "OnlyInDropDown", typeof(bool), typeof(ComboHelper), new PropertyMetadata(false, OnChanged));

    public static bool GetOnlyInDropDown(DependencyObject d) => (bool)d.GetValue(OnlyInDropDownProperty);
    public static void SetOnlyInDropDown(DependencyObject d, bool value) => d.SetValue(OnlyInDropDownProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement fe && e.NewValue is true) fe.Loaded += OnLoaded;
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        var fe = (FrameworkElement)sender;
        for (DependencyObject? p = fe; p != null; p = VisualTreeHelper.GetParent(p))
            if (p is ComboBoxItem) return; // in der Liste: so lassen
        fe.Visibility = Visibility.Collapsed;
    }
}
