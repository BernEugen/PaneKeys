using PaneKeys.Models;

namespace PaneKeys.ViewModels;

public sealed class LabeledOption<T>
{
    public LabeledOption(string label, T value)
    {
        Label = label;
        Value = value;
    }

    public string Label { get; }

    public T Value { get; }

    public override string ToString() => Label;
}

public static class OptionLists
{
    public static IReadOnlyList<LabeledOption<ShortcutActionKind>> Actions { get; } =
    [
        new("Center (keep size)", ShortcutActionKind.Center),
        new("Resize and place", ShortcutActionKind.ResizeAndPlace),
        new("Fill a corner", ShortcutActionKind.FillCorner),
        new("Move to top edge", ShortcutActionKind.TopEdge),
        new("Move to bottom edge", ShortcutActionKind.BottomEdge),
        new("Move to left edge", ShortcutActionKind.LeftEdge),
        new("Move to right edge", ShortcutActionKind.RightEdge),
        new("Grow (keep shape)", ShortcutActionKind.Grow),
        new("Shrink (keep shape)", ShortcutActionKind.Shrink),
        new("Undo last move", ShortcutActionKind.Undo)
    ];

    public static IReadOnlyList<LabeledOption<HorizontalPlacement>> Horizontal { get; } =
    [
        new("Left", HorizontalPlacement.Left),
        new("Center", HorizontalPlacement.Center),
        new("Right", HorizontalPlacement.Right)
    ];

    public static IReadOnlyList<LabeledOption<CornerPlacement>> Corners { get; } =
    [
        new("Top left", CornerPlacement.TopLeft),
        new("Top right", CornerPlacement.TopRight),
        new("Bottom left", CornerPlacement.BottomLeft),
        new("Bottom right", CornerPlacement.BottomRight)
    ];

    public static IReadOnlyList<LabeledOption<VerticalPlacement>> Vertical { get; } =
    [
        new("Top", VerticalPlacement.Top),
        new("Center", VerticalPlacement.Center),
        new("Bottom", VerticalPlacement.Bottom)
    ];

    /// <summary>
    /// Card backgrounds. Light tints, so the white fields and dark text on a card stay readable.
    /// The value is what <c>config.json</c> stores; null is the plain card, white or dark gray.
    /// </summary>
    public static IReadOnlyList<LabeledOption<string?>> CardColors { get; } =
    [
        new("Plain", null),
        new("Blue", "#E8F1FB"),
        new("Green", "#E6F4EA"),
        new("Yellow", "#FDF5D8"),
        new("Orange", "#FDEBDD"),
        new("Red", "#FBE5E5"),
        new("Purple", "#EFE7FA"),
        new("Gray", "#EEF0F3")
    ];

    public static IReadOnlyList<LabeledOption<SizeScaleMode>> Scaling { get; } =
    [
        new("Physical pixels", SizeScaleMode.Physical),
        new("Ignore scaling", SizeScaleMode.IgnoreScaling),
        new("Percent of screen", SizeScaleMode.PercentOfScreen)
    ];
}
