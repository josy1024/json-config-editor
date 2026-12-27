namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Chip über der Liste: "Alle" (ohne Abschnitt) oder ein Abschnitt.</summary>
public sealed class ChipViewModel(string label, int count, SectionViewModel? section) : ObservableObject
{
    private bool _isSelected;
    private bool _isVisible = true;
    private int _count = count;
    public string Label { get; } = label;
    public int Count
    {
        get => _count;
        private set => Set(ref _count, value);
    }
    public SectionViewModel? Section { get; } = section;
    public Action<ChipViewModel>? Selected { get; set; }
    public bool IsVisible
    {
        get => _isVisible;
        set => Set(ref _isVisible, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (Set(ref _isSelected, value) && value) Selected?.Invoke(this);
        }
    }

    internal void UpdateCount(int count) => Count = count;
}
