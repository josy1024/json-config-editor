using JsonConfigEditor.Core;

namespace JsonConfigEditor.Wpf.ViewModels;

/// <summary>Ein Abschnitt mit seinen Karten.</summary>
public sealed class SectionViewModel : ObservableObject
{
    private bool _isVisible = true;
    private bool _hasVisibleFields;

    public SectionViewModel(ConfigSection section, IEnumerable<FieldViewModel> fields)
    {
        Section = section;
        Fields = fields.ToList();
    }

    public ConfigSection Section { get; }
    public string Name => Section.Name;
    public string Label => Section.Label;
    public string? Description => Section.Description;
    public bool HasDescription => !string.IsNullOrWhiteSpace(Section.Description);
    public string? Hint => Section.Hint;
    public bool HasHint => !string.IsNullOrWhiteSpace(Section.Hint);
    public string Glyph => Icons.For(Section.Icon, Section.Name);
    public IReadOnlyList<FieldViewModel> Fields { get; }
    public int VisibleCount => Fields.Count(f => f.IsVisible);
    public int Count => Fields.Count(f => FieldFilter.IsListed(f.Field));

    public bool HasVisibleFields
    {
        get => _hasVisibleFields;
        set => Set(ref _hasVisibleFields, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => Set(ref _isVisible, value);
    }

    internal void RaiseHint()
    {
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(HasHint));
    }

    internal void RaiseCounts()
    {
        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(Count));
    }
}
