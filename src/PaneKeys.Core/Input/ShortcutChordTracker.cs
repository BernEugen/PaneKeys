using PaneKeys.Models;

namespace PaneKeys.Input;

/// <summary>
/// Builds one shortcut from key transitions. Modifier state comes only from those
/// transitions, because a low-level hook that swallows keys runs before Windows
/// updates <c>GetAsyncKeyState</c>.
/// </summary>
public sealed class ShortcutChordTracker
{
    private const int Left = 1;
    private const int Right = 2;
    private const int Generic = 4;
    private const int VkEscape = 0x1B;

    private static readonly int[] ModifierVirtualKeys =
    [
        0x10, 0x11, 0x12, 0x5B, 0x5C, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5
    ];

    private int _windows;
    private int _control;
    private int _alt;
    private int _shift;
    private bool _finished;
    private int _heldKey;

    public bool IsFinished => _finished;

    public bool IsReleased => _finished && _heldKey == 0 && _windows == 0 && _control == 0 && _alt == 0 && _shift == 0;

    public void Reset()
    {
        _windows = 0;
        _control = 0;
        _alt = 0;
        _shift = 0;
        _finished = false;
        _heldKey = 0;
    }

    /// <summary>Marks modifiers that are already held when listening starts.</summary>
    public void Seed(Func<int, bool> isDown)
    {
        _windows = 0;
        _control = 0;
        _alt = 0;
        _shift = 0;
        foreach (int virtualKey in ModifierVirtualKeys)
        {
            if (isDown(virtualKey))
            {
                Note(virtualKey, true);
            }
        }
    }

    /// <summary>
    /// Feeds one key transition. <paramref name="altDown"/> is the hook's Alt flag on that event.
    /// Returns true when the chord is committed or Esc cancels.
    /// </summary>
    public bool Apply(int virtualKey, bool down, bool altDown, out HotkeyGesture? gesture, out bool cancel)
    {
        gesture = null;
        cancel = false;

        if (HotkeyText.IsModifier(virtualKey))
        {
            Note(virtualKey, down);
            return false;
        }

        if (!down)
        {
            if (virtualKey == _heldKey)
            {
                _heldKey = 0;
            }

            return false;
        }

        if (_finished)
        {
            return false;
        }

        if (altDown && _alt == 0)
        {
            _alt |= Generic;
        }

        _finished = true;
        _heldKey = virtualKey;

        if (virtualKey == VkEscape && _windows == 0 && _control == 0 && _alt == 0 && _shift == 0)
        {
            cancel = true;
            return true;
        }

        gesture = new HotkeyGesture
        {
            Windows = _windows != 0,
            Control = _control != 0,
            Alt = _alt != 0,
            Shift = _shift != 0,
            VirtualKey = virtualKey
        };
        return true;
    }

    private void Note(int virtualKey, bool down)
    {
        switch (virtualKey)
        {
            case 0x5B:
                Change(ref _windows, Left, down);
                break;
            case 0x5C:
                Change(ref _windows, Right, down);
                break;
            case 0xA2:
                Change(ref _control, Left, down);
                break;
            case 0xA3:
                Change(ref _control, Right, down);
                break;
            case 0x11:
                Change(ref _control, Generic, down);
                break;
            case 0xA4:
                Change(ref _alt, Left, down);
                break;
            case 0xA5:
                Change(ref _alt, Right, down);
                break;
            case 0x12:
                Change(ref _alt, Generic, down);
                break;
            case 0xA0:
                Change(ref _shift, Left, down);
                break;
            case 0xA1:
                Change(ref _shift, Right, down);
                break;
            case 0x10:
                Change(ref _shift, Generic, down);
                break;
        }
    }

    private static void Change(ref int bits, int bit, bool down)
    {
        if (down)
        {
            bits |= bit;
            return;
        }

        bits &= ~bit;
        if ((bits & (Left | Right)) == 0)
        {
            bits &= ~Generic;
        }
    }
}
