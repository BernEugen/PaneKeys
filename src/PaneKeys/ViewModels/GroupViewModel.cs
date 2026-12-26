using System.Windows.Input;
using PaneKeys.Models;
using Brush = System.Windows.Media.Brush;

namespace PaneKeys.ViewModels;

/// <summary>
/// One color group in the window: the cards that share a color, with a header that names
/// the group and folds it. The name and fold state are saved per color.
/// </summary>
public sealed class GroupViewModel : ObservableObject
{
    private readonly ColorSettingsViewModel _colorSettings;
    private string? _name;
    private bool _expanded;
    private IReadOnlyList<ShortcutItemViewModel> _items = [];

    public GroupViewModel(string? color, string? name, bool collapsed, ColorSettingsViewModel colorSettings)
    {
        _colorSettings = colorSettings;
        Color = color;
        _name = name;
        _expanded = !collapsed;
        ToggleCommand = new RelayCommand(_ => IsExpanded = !IsExpanded);
    }

    /// <summary>Raised when the name or fold state changes, so it can be saved.</summary>
    public event Action? Changed;

    /// <summary><c>#RRGGBB</c>, or null for white.</summary>
    public string? Color { get; }

    public Brush Brush => _colorSettings.ToBrush(Color);

    /// <summary>Redraws the swatch after the color strength changed.</summary>
    public void RefreshBrush() => Raise(nameof(Brush));

    /// <summary>The color's own name, such as "Blue", used when the group has no name of its own.</summary>
    public string ColorLabel =>
        OptionLists.CardColors.FirstOrDefault(option => option.Value == Color)?.Label ?? Color ?? "Plain";

    /// <summary>
    /// The group name shown in the header. Clearing it goes back to the color's name.
    /// </summary>
    public string Name
    {
        get => _name ?? ColorLabel;
        set
        {
            string? cleaned = string.IsNullOrWhiteSpace(value) || value.Trim() == ColorLabel ? null : value.Trim();
            if (cleaned == _name)
            {
                Raise();
                return;
            }

            _name = cleaned;
            Raise();
            Changed?.Invoke();
        }
    }

    public bool IsExpanded
    {
        get => _expanded;
        set
        {
            if (Set(ref _expanded, value))
            {
                Raise(nameof(ToggleGlyph));
                Changed?.Invoke();
            }
        }
    }

    public string ToggleGlyph => _expanded ? "▾" : "▸";

    public ICommand ToggleCommand { get; }

    public IReadOnlyList<ShortcutItemViewModel> Items => _items;

    public string CountText => _items.Count == 1 ? "1 shortcut" : $"{_items.Count} shortcuts";

    public void SetItems(IReadOnlyList<ShortcutItemViewModel> items)
    {
        _items = items;
        Raise(nameof(Items));
        Raise(nameof(CountText));
    }

    public GroupSettings ToSettings() => new()
    {
        Color = Color,
        Name = _name,
        Collapsed = !_expanded
    };
}
