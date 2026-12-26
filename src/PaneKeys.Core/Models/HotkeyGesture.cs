using System.Text.Json.Serialization;

namespace PaneKeys.Models;

/// <summary>
/// A global shortcut. At least one modifier is required so a plain letter is never captured.
/// </summary>
public sealed class HotkeyGesture : IEquatable<HotkeyGesture>
{
    public bool Control { get; set; }

    public bool Alt { get; set; }

    public bool Shift { get; set; }

    public bool Windows { get; set; }

    /// <summary>Win32 virtual-key code of the non-modifier key. 0 means unset.</summary>
    public int VirtualKey { get; set; }

    [JsonIgnore]
    public bool HasModifier => Control || Alt || Shift || Windows;

    [JsonIgnore]
    public bool IsValid => HasModifier && VirtualKey != 0 && !HotkeyText.IsModifier(VirtualKey);

    [JsonIgnore]
    public string Display => HotkeyText.Format(this);

    public bool Equals(HotkeyGesture? other)
    {
        if (other is null)
        {
            return false;
        }

        return Control == other.Control
            && Alt == other.Alt
            && Shift == other.Shift
            && Windows == other.Windows
            && VirtualKey == other.VirtualKey;
    }

    public override bool Equals(object? obj) => Equals(obj as HotkeyGesture);

    public override int GetHashCode() => HashCode.Combine(Control, Alt, Shift, Windows, VirtualKey);

    public HotkeyGesture Clone() => new()
    {
        Control = Control,
        Alt = Alt,
        Shift = Shift,
        Windows = Windows,
        VirtualKey = VirtualKey
    };
}

public static class HotkeyText
{
    public static bool IsModifier(int virtualKey) => virtualKey is
        0x10 or 0x11 or 0x12 or
        0x5B or 0x5C or
        0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5;

    public static string Format(HotkeyGesture gesture)
    {
        var parts = new List<string>(5);
        if (gesture.Windows)
        {
            parts.Add("Win");
        }

        if (gesture.Control)
        {
            parts.Add("Ctrl");
        }

        if (gesture.Alt)
        {
            parts.Add("Alt");
        }

        if (gesture.Shift)
        {
            parts.Add("Shift");
        }

        if (gesture.VirtualKey != 0)
        {
            parts.Add(KeyName(gesture.VirtualKey));
        }

        return parts.Count == 0 ? "Not set" : string.Join(" + ", parts);
    }

    public static string KeyName(int virtualKey) => virtualKey switch
    {
        >= 0x30 and <= 0x39 => ((char)virtualKey).ToString(),
        >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
        >= 0x70 and <= 0x87 => "F" + (virtualKey - 0x6F),
        >= 0x60 and <= 0x69 => "Num " + (virtualKey - 0x60),
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x13 => "Pause",
        0x14 => "Caps Lock",
        0x1B => "Esc",
        0x20 => "Space",
        0x21 => "Page Up",
        0x22 => "Page Down",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "Left",
        0x26 => "Up",
        0x27 => "Right",
        0x28 => "Down",
        0x2C => "Print Screen",
        0x2D => "Insert",
        0x2E => "Delete",
        0x6A => "Num *",
        0x6B => "Num +",
        0x6D => "Num -",
        0x6E => "Num .",
        0x6F => "Num /",
        0x90 => "Num Lock",
        0x91 => "Scroll Lock",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => "Key " + virtualKey
    };
}
