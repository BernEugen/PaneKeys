namespace PaneKeys.Models;

/// <summary>
/// The saved name and fold state of one color group in the window.
/// Cards with the same <see cref="ShortcutItem.Color"/> form a group; this is keyed by that color.
/// </summary>
public sealed class GroupSettings
{
    /// <summary><c>#RRGGBB</c>, or null for the white group.</summary>
    public string? Color { get; set; }

    /// <summary>The name shown in the group header. Null shows the color's own name, such as "Blue".</summary>
    public string? Name { get; set; }

    /// <summary>True when the group is folded, so only its header shows.</summary>
    public bool Collapsed { get; set; }
}
