using System.Globalization;
using PaneKeys.Configuration;
using Brush = System.Windows.Media.Brush;
using PaneKeys.Models;

namespace PaneKeys.ViewModels;

public sealed class ShortcutItemViewModel : ObservableObject
{
    private string _name;
    private bool _enabled;
    private HotkeyGesture _hotkey;
    private ShortcutActionKind _action;
    private int _width;
    private int _height;
    private string _widthText;
    private string _heightText;
    private HorizontalPlacement _horizontal;
    private VerticalPlacement _vertical;
    private CornerPlacement _corner;
    private SizeScaleMode _scaling;
    private (int Width, int Height) _otherSize;
    private string? _error;
    private bool _recording;
    private string? _color;

    public ShortcutItemViewModel(ShortcutItem item, ResizeSettingsViewModel resizeSettings, ColorSettingsViewModel colorSettings)
    {
        ColorSettings = colorSettings;
        ResizeSettings = resizeSettings;
        Id = item.Id;
        _name = item.Name;
        _enabled = item.Enabled;
        _hotkey = item.Hotkey.Clone();
        _action = item.Action;
        _width = item.Width;
        _height = item.Height;
        _widthText = item.Width.ToString(CultureInfo.InvariantCulture);
        _heightText = item.Height.ToString(CultureInfo.InvariantCulture);
        _horizontal = item.Horizontal;
        _vertical = item.Vertical;
        _corner = item.Corner;
        _scaling = item.Scaling;
        _otherSize = item.Scaling == SizeScaleMode.PercentOfScreen ? (1280, 800) : (50, 50);
        _color = ConfigStore.NormalizeColor(item.Color);
    }

    public Guid Id { get; }

    /// <summary>The step and hold settings shared by every Grow and Shrink card.</summary>
    public ResizeSettingsViewModel ResizeSettings { get; }

    public ColorSettingsViewModel ColorSettings { get; }

    /// <summary>Redraws the card after the color strength changed.</summary>
    public void RefreshBrush() => Raise(nameof(CardBrush));

    public event Action? UserEdited;

    public string Name
    {
        get => _name;
        set
        {
            if (Set(ref _name, value))
            {
                UserEdited?.Invoke();
            }
        }
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (Set(ref _enabled, value))
            {
                UserEdited?.Invoke();
            }
        }
    }

    public HotkeyGesture Hotkey => _hotkey;

    public string HotkeyButtonText => _recording ? "Press keys…  Esc cancels" : _hotkey.Display;

    public bool IsRecording => _recording;

    public ShortcutActionKind Action
    {
        get => _action;
        set
        {
            if (!Set(ref _action, value))
            {
                return;
            }

            Raise(nameof(ActionOption));
            Raise(nameof(ShowSizeFields));
            Raise(nameof(ShowCenterVertical));
            Raise(nameof(ShowCorner));
            Raise(nameof(ShowResizeSettings));
            Raise(nameof(ActionDescription));
            UserEdited?.Invoke();
        }
    }

    public LabeledOption<ShortcutActionKind>? ActionOption
    {
        get => OptionLists.Actions.FirstOrDefault(option => option.Value == _action);
        set
        {
            if (value is not null)
            {
                Action = value.Value;
            }
        }
    }

    public bool ShowSizeFields => _action == ShortcutActionKind.ResizeAndPlace;

    public bool ShowCenterVertical => _action == ShortcutActionKind.Center;

    public bool ShowCorner => _action == ShortcutActionKind.FillCorner;

    public bool ShowResizeSettings => _action is ShortcutActionKind.Grow or ShortcutActionKind.Shrink;

    public string ActionDescription => _action switch
    {
        ShortcutActionKind.Center =>
            "Keeps the current size and centers the window horizontally. Vertical places it at the top, center, or bottom of the work area.",
        ShortcutActionKind.FillCorner =>
            "Makes the window a quarter of the work area and puts it in the corner you choose. Four shortcuts, one for each corner, arrange four windows in a 2×2 grid.",
        ShortcutActionKind.LeftEdge =>
            "Moves the window against the left edge of the work area. Its size and vertical position stay as they are.",
        ShortcutActionKind.RightEdge =>
            "Moves the window against the right edge of the work area. Its size and vertical position stay as they are.",
        ShortcutActionKind.TopEdge =>
            "Moves the window against the top edge of the work area. Its size and horizontal position stay as they are.",
        ShortcutActionKind.BottomEdge =>
            "Moves the window against the bottom edge of the work area, above the taskbar. Its size and horizontal position stay as they are.",
        ShortcutActionKind.Grow =>
            "Makes the window larger by the step and keeps its shape. A window stuck to an edge stays stuck to it. It stops when the width or height fills the work area.",
        ShortcutActionKind.Shrink =>
            "Makes the window smaller by the step and keeps its shape. A window stuck to an edge stays stuck to it. It stops at a tenth of the work area. One Shrink undoes one Grow.",
        ShortcutActionKind.Undo =>
            "Puts back the window that a shortcut moved last, as it was before that move. A maximized window is maximized again. Press it again to step further back, up to 20 moves. The list is cleared when the app quits.",
        _ =>
            "Sets the visible size, then places that rectangle in the work area."
    };

    public SizeScaleMode Scaling
    {
        get => _scaling;
        set
        {
            bool wasPercent = _scaling == SizeScaleMode.PercentOfScreen;
            if (!Set(ref _scaling, value))
            {
                return;
            }

            if (wasPercent != (value == SizeScaleMode.PercentOfScreen))
            {
                SwapSize();
            }

            Raise(nameof(SizeUnit));
            Raise(nameof(ScalingOption));
            Raise(nameof(ScalingDescription));
            UserEdited?.Invoke();
        }
    }

    public LabeledOption<SizeScaleMode>? ScalingOption
    {
        get => OptionLists.Scaling.FirstOrDefault(option => option.Value == _scaling);
        set
        {
            if (value is not null)
            {
                Scaling = value.Value;
            }
        }
    }

    public string SizeUnit => _scaling == SizeScaleMode.PercentOfScreen ? "%" : "px";

    /// <summary>Pixels make no sense as percentages, so each keeps its own size while the card is open.</summary>
    private void SwapSize()
    {
        (int width, int height) = _otherSize;
        _otherSize = (_width, _height);
        _width = width;
        _height = height;
        _widthText = width.ToString(CultureInfo.InvariantCulture);
        _heightText = height.ToString(CultureInfo.InvariantCulture);
        Raise(nameof(WidthText));
        Raise(nameof(HeightText));
    }

    public string ScalingDescription => _scaling switch
    {
        SizeScaleMode.PercentOfScreen =>
            "Percent of screen takes a share of the space without the taskbar, on whichever monitor the window is. 50 × 100 is half of the screen.",
        SizeScaleMode.IgnoreScaling =>
            "Ignore scaling treats the size as a 100% size and multiplies it by this monitor's scale. At 150%, 1600×1000 becomes 2400×1500 screen pixels, so the window looks like 1600×1000.",
        _ =>
            "Physical pixels use the size as typed. On a scaled monitor the window looks smaller, because those pixels cover less of the screen."
    };

    public string WidthText
    {
        get => _widthText;
        set
        {
            if (!Set(ref _widthText, value))
            {
                return;
            }

            _width = ParseSize(value);
            UserEdited?.Invoke();
        }
    }

    public string HeightText
    {
        get => _heightText;
        set
        {
            if (!Set(ref _heightText, value))
            {
                return;
            }

            _height = ParseSize(value);
            UserEdited?.Invoke();
        }
    }

    public HorizontalPlacement Horizontal
    {
        get => _horizontal;
        set
        {
            if (!Set(ref _horizontal, value))
            {
                return;
            }

            Raise(nameof(HorizontalOption));
            UserEdited?.Invoke();
        }
    }

    public LabeledOption<HorizontalPlacement>? HorizontalOption
    {
        get => OptionLists.Horizontal.FirstOrDefault(option => option.Value == _horizontal);
        set
        {
            if (value is not null)
            {
                Horizontal = value.Value;
            }
        }
    }

    public VerticalPlacement Vertical
    {
        get => _vertical;
        set
        {
            if (!Set(ref _vertical, value))
            {
                return;
            }

            Raise(nameof(VerticalOption));
            UserEdited?.Invoke();
        }
    }

    public LabeledOption<VerticalPlacement>? VerticalOption
    {
        get => OptionLists.Vertical.FirstOrDefault(option => option.Value == _vertical);
        set
        {
            if (value is not null)
            {
                Vertical = value.Value;
            }
        }
    }

    public CornerPlacement Corner
    {
        get => _corner;
        set
        {
            if (!Set(ref _corner, value))
            {
                return;
            }

            Raise(nameof(CornerOption));
            UserEdited?.Invoke();
        }
    }

    public LabeledOption<CornerPlacement>? CornerOption
    {
        get => OptionLists.Corners.FirstOrDefault(option => option.Value == _corner);
        set
        {
            if (value is not null)
            {
                Corner = value.Value;
            }
        }
    }

    /// <summary>The card's background as <c>#RRGGBB</c>, or null for white.</summary>
    public string? Color
    {
        get => _color;
        set
        {
            if (!Set(ref _color, ConfigStore.NormalizeColor(value)))
            {
                return;
            }

            Raise(nameof(ColorOption));
            Raise(nameof(CardBrush));
            UserEdited?.Invoke();
        }
    }

    /// <summary>The palette entry for <see cref="Color"/>. A hand-edited color outside the palette shows no entry.</summary>
    public LabeledOption<string?>? ColorOption
    {
        get => OptionLists.CardColors.FirstOrDefault(option => option.Value == _color);
        set
        {
            if (value is not null)
            {
                Color = value.Value;
            }
        }
    }

    public Brush CardBrush => ColorSettings.ToBrush(_color);

    public string? Error
    {
        get => _error;
        set => Set(ref _error, value);
    }

    public void SetRecording(bool recording)
    {
        if (Set(ref _recording, recording, nameof(IsRecording)))
        {
            Raise(nameof(HotkeyButtonText));
        }
    }

    public void SetHotkey(HotkeyGesture gesture)
    {
        _hotkey = gesture.Clone();
        Raise(nameof(HotkeyButtonText));
        UserEdited?.Invoke();
    }

    public ShortcutItem ToItem()
    {
        return new ShortcutItem
        {
            Id = Id,
            Name = string.IsNullOrWhiteSpace(_name) ? "Shortcut" : _name.Trim(),
            Enabled = _enabled,
            Hotkey = _hotkey.Clone(),
            Action = _action,
            Width = _width,
            Height = _height,
            Scaling = _scaling,
            Horizontal = _horizontal,
            Vertical = _vertical,
            Corner = _corner,
            Color = _color
        };
    }

    private static int ParseSize(string text)
    {
        return int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : 0;
    }
}
