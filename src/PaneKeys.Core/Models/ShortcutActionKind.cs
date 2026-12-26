namespace PaneKeys.Models;

/// <summary>
/// What a shortcut does to the active window.
/// Add a new value here, then handle it in <c>PlacementRequest</c>, the settings card, and the docs.
/// </summary>
public enum ShortcutActionKind
{
    /// <summary>Keep the current visible size and center the window in the work area.</summary>
    Center = 0,

    /// <summary>Set a visible size and align that rectangle inside the work area.</summary>
    ResizeAndPlace = 1,

    /// <summary>Keep the size and move the window against the left edge of the work area.</summary>
    LeftEdge = 2,

    /// <summary>Keep the size and move the window against the right edge of the work area.</summary>
    RightEdge = 3,

    /// <summary>Put back the window that a shortcut moved last, as it was before that move.</summary>
    Undo = 4,

    /// <summary>Enlarge the window by the resize step, keeping its aspect ratio.</summary>
    Grow = 5,

    /// <summary>Reduce the window by the resize step, keeping its aspect ratio.</summary>
    Shrink = 6,

    /// <summary>Keep the size and move the window against the top edge of the work area.</summary>
    TopEdge = 7,

    /// <summary>Keep the size and move the window against the bottom edge of the work area.</summary>
    BottomEdge = 8,

    /// <summary>Make the window a quarter of the work area and put it in the chosen corner.</summary>
    FillCorner = 9
}
