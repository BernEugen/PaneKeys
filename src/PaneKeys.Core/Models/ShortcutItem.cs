namespace PaneKeys.Models;

/// <summary>One saved shortcut and the action it performs on the active window.</summary>
public sealed class ShortcutItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "Shortcut";

    public bool Enabled { get; set; } = true;

    public HotkeyGesture Hotkey { get; set; } = new();

    public ShortcutActionKind Action { get; set; } = ShortcutActionKind.Center;

    /// <summary>Visible width typed on the card. <see cref="Scaling"/> decides whether this is already in screen pixels.</summary>
    public int Width { get; set; } = 1600;

    /// <summary>Visible height typed on the card. <see cref="Scaling"/> decides whether this is already in screen pixels.</summary>
    public int Height { get; set; } = 1000;

    /// <summary>Physical pixels leave the typed size unchanged. Ignore scaling enlarges it by the monitor scale.</summary>
    public SizeScaleMode Scaling { get; set; } = SizeScaleMode.Physical;

    public HorizontalPlacement Horizontal { get; set; } = HorizontalPlacement.Center;

    public VerticalPlacement Vertical { get; set; } = VerticalPlacement.Center;

    /// <summary>Used only by <see cref="ShortcutActionKind.FillCorner"/>.</summary>
    public CornerPlacement Corner { get; set; } = CornerPlacement.TopLeft;

    /// <summary>
    /// Background of this card in the window, as <c>#RRGGBB</c>. Null means the default white.
    /// Only the look of the card; it does not change what the shortcut does.
    /// </summary>
    public string? Color { get; set; }
}
