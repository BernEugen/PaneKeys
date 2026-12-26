namespace PaneKeys.Models;

/// <summary>How a shortcut turns the typed width and height into screen pixels.</summary>
public enum SizeScaleMode
{
    /// <summary>The typed size is already in physical screen pixels.</summary>
    Physical = 0,

    /// <summary>
    /// The typed size is the size at 100% scaling. It is multiplied by the monitor DPI
    /// so the window looks that large on a scaled screen.
    /// </summary>
    IgnoreScaling = 1,

    /// <summary>Width and height are percentages of the work area.</summary>
    PercentOfScreen = 2
}
