using System.Runtime.InteropServices;
using System.Windows.Interop;
using PaneKeys.Models;

namespace PaneKeys.Input;

internal readonly record struct HotkeyBinding(Guid ItemId, HotkeyGesture Gesture);

internal readonly record struct HotkeyBindResult(Guid ItemId, bool Registered, string? Error);

/// <summary>Registers system-wide shortcuts on the settings window and raises the matching item id.</summary>
internal sealed class HotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private readonly List<int> _ids = [];
    private readonly Dictionary<int, Guid> _map = [];
    private HwndSource? _source;

    public event Action<Guid>? Pressed;

    public bool IsAttached => _source is not null;

    public void Attach(HwndSource source)
    {
        if (_source is not null)
        {
            return;
        }

        _source = source;
        source.AddHook(WndProc);
    }

    public IReadOnlyList<HotkeyBindResult> Replace(IReadOnlyList<HotkeyBinding> bindings)
    {
        if (_source is null)
        {
            return [];
        }

        UnregisterAll();
        var results = new List<HotkeyBindResult>(bindings.Count);
        int id = 1;
        foreach (HotkeyBinding binding in bindings)
        {
            if (!binding.Gesture.IsValid)
            {
                results.Add(new HotkeyBindResult(
                    binding.ItemId,
                    false,
                    "Use Win, Ctrl, Alt, or Shift together with a key."));
                continue;
            }

            if (!Register(id, binding.Gesture))
            {
                int error = Marshal.GetLastWin32Error();
                string message = error == ErrorHotkeyAlreadyRegistered
                    ? "Windows did not register this shortcut. Windows or another program is using it."
                    : "Windows did not register this shortcut.";
                results.Add(new HotkeyBindResult(binding.ItemId, false, message));
                PaneKeys.AppLog.Write($"RegisterHotKey failed for {binding.Gesture.Display}: Win32 {error}");
                continue;
            }

            _ids.Add(id);
            _map[id] = binding.ItemId;
            results.Add(new HotkeyBindResult(binding.ItemId, true, null));
            id++;
        }

        return results;
    }

    /// <summary>Whether Windows accepts the shortcut now. Tries it, and lets go of it at once.</summary>
    public bool IsFree(HotkeyGesture gesture)
    {
        const int TrialId = 0xBFFF; // The highest id an app may use. Cards count up from 1.
        if (_source is null)
        {
            return true;
        }

        if (!Register(TrialId, gesture))
        {
            return false;
        }

        UnregisterHotKey(_source.Handle, TrialId);
        return true;
    }

    private bool Register(int id, HotkeyGesture gesture)
    {
        uint modifiers = ModNoRepeat
            | (gesture.Alt ? ModAlt : 0)
            | (gesture.Control ? ModControl : 0)
            | (gesture.Shift ? ModShift : 0)
            | (gesture.Windows ? ModWin : 0);
        return RegisterHotKey(_source!.Handle, id, modifiers, (uint)gesture.VirtualKey);
    }

    public void Dispose()
    {
        UnregisterAll();
        if (_source is not null)
        {
            _source.RemoveHook(WndProc);
            _source = null;
        }
    }

    private void UnregisterAll()
    {
        if (_source is not null)
        {
            foreach (int id in _ids)
            {
                UnregisterHotKey(_source.Handle, id);
            }
        }

        _ids.Clear();
        _map.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _map.TryGetValue(wParam.ToInt32(), out Guid itemId))
        {
            handled = true;
            Pressed?.Invoke(itemId);
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
