using PaneKeys.Configuration;
using PaneKeys.Placement;

namespace PaneKeys.Models;

public sealed class AppConfig
{
    /// <summary>
    /// 2 added the Undo shortcut, 3 added Grow and Shrink. <c>ConfigStore</c> adds them to older files.
    /// </summary>
    public const int CurrentVersion = 3;

    public int Version { get; set; } = CurrentVersion;

    public List<ShortcutItem> Items { get; set; } = [];

    /// <summary>Whether the info panel at the bottom of the window shows its details. Folded by default.</summary>
    public bool DetailsExpanded { get; set; }

    /// <summary>How much one Grow or Shrink changes the width and height, in percent. Shared by all such cards.</summary>
    public int ResizeStepPercent { get; set; } = PlacementMath.DefaultStepPercent;

    /// <summary>How strong the card colors are drawn. The colors saved on the cards do not change with it.</summary>
    public int ColorStrength { get; set; } = CardShade.DefaultStrength;

    public bool DarkMode { get; set; }

    public const int DefaultHoldDelayMs = 400;

    public const int MinHoldDelayMs = 200;

    public const int MaxHoldDelayMs = 1500;

    /// <summary>Whether holding a Grow or Shrink shortcut repeats it.</summary>
    public bool RepeatWhileHeld { get; set; } = true;

    /// <summary>How long a Grow or Shrink shortcut is held before it repeats.</summary>
    public int HoldDelayMs { get; set; } = DefaultHoldDelayMs;

    public static int ClampHoldDelay(int milliseconds) => Math.Clamp(milliseconds, MinHoldDelayMs, MaxHoldDelayMs);

    /// <summary>
    /// Names, fold state, and order of the color groups. The list order is the window order; colors with
    /// no entry come after, in palette order, with their own name, unfolded.
    /// </summary>
    public List<GroupSettings> Groups { get; set; } = [];

    public static AppConfig CreateDefault()
    {
        // From the card palette in OptionLists.
        const string blue = "#E8F1FB";
        const string green = "#E6F4EA";
        const string orange = "#FDEBDD";

        var config = new AppConfig
        {
            Version = CurrentVersion,
            Items =
            [
                new ShortcutItem
                {
                    Name = "Center",
                    Hotkey = new HotkeyGesture
                    {
                        Windows = true,
                        Alt = true,
                        VirtualKey = 0x43 // C
                    },
                    Action = ShortcutActionKind.ResizeAndPlace,
                    Scaling = SizeScaleMode.PercentOfScreen,
                    Width = 70,
                    Height = 80,
                    Horizontal = HorizontalPlacement.Center,
                    Vertical = VerticalPlacement.Center
                },
                CreateEdge("Top edge", ShortcutActionKind.TopEdge, 0x26),
                CreateEdge("Bottom edge", ShortcutActionKind.BottomEdge, 0x28),
                CreateEdge("Left edge", ShortcutActionKind.LeftEdge, 0x25),
                CreateEdge("Right edge", ShortcutActionKind.RightEdge, 0x27),
                CreateGrow(),
                CreateShrink(),
                CreateUndo()
            ],
            Groups =
            [
                new GroupSettings { Color = blue, Name = "Sizes", Collapsed = true },
                new GroupSettings { Color = green, Name = "Edges", Collapsed = true },
                new GroupSettings { Color = orange, Name = "Grow, shrink, undo", Collapsed = true }
            ]
        };

        foreach (ShortcutItem item in config.Items)
        {
            item.Color = item.Action switch
            {
                ShortcutActionKind.ResizeAndPlace => blue,
                ShortcutActionKind.Grow or ShortcutActionKind.Shrink or ShortcutActionKind.Undo => orange,
                _ => green
            };
        }

        return config;
    }

    /// <summary>Win+Ctrl+Shift with an arrow, because Windows itself uses Win+Alt with the arrows.</summary>
    private static ShortcutItem CreateEdge(string name, ShortcutActionKind action, int arrow) => new()
    {
        Name = name,
        Hotkey = new HotkeyGesture
        {
            Windows = true,
            Control = true,
            Shift = true,
            VirtualKey = arrow
        },
        Action = action
    };

    public static ShortcutItem CreateUndo() => new()
    {
        Name = "Undo last move",
        Enabled = true,
        Hotkey = new HotkeyGesture
        {
            Windows = true,
            Alt = true,
            VirtualKey = 0x08 // Backspace
        },
        Action = ShortcutActionKind.Undo
    };

    public static ShortcutItem CreateGrow() => new()
    {
        Name = "Grow window",
        Enabled = true,
        Hotkey = new HotkeyGesture
        {
            Windows = true,
            Alt = true,
            VirtualKey = 0xBB // =
        },
        Action = ShortcutActionKind.Grow
    };

    public static ShortcutItem CreateShrink() => new()
    {
        Name = "Shrink window",
        Enabled = true,
        Hotkey = new HotkeyGesture
        {
            Windows = true,
            Alt = true,
            VirtualKey = 0xBD // -
        },
        Action = ShortcutActionKind.Shrink
    };
}
