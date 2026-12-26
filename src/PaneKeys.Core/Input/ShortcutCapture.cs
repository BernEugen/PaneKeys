using System.Runtime.InteropServices;
using PaneKeys.Models;

namespace PaneKeys.Input;

/// <summary>
/// Listens for one shortcut while the user is reassigning it.
/// Keys are swallowed so the Windows key does not open the Start menu.
/// The hook stays up until the chord is released.
/// </summary>
public sealed class ShortcutCapture : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int LlkhfAltDown = 0x20;
    private const int LlkhfUp = 0x80;

    private readonly Action<Action> _post;
    private readonly HookProc _proc;
    private readonly ShortcutChordTracker _tracker = new();
    private IntPtr _hook;
    private bool _capturing;
    private bool _releasePosted;
    private int _generation;

    /// <param name="post">
    /// Runs a callback after the hook has returned. Raising it on the hook stack
    /// can deadlock <c>UnhookWindowsHookEx</c>.
    /// </param>
    public ShortcutCapture(Action<Action> post)
    {
        _post = post ?? throw new ArgumentNullException(nameof(post));
        _proc = Hook;
    }

    public event Action<HotkeyGesture>? Captured;

    public event Action? Cancelled;

    public void Begin()
    {
        End();
        _tracker.Reset();
        // Keys already held, sampled before the hook exists. Inside the hook,
        // GetAsyncKeyState still shows the state from before a swallowed key.
        _tracker.Seed(static virtualKey => (GetAsyncKeyState(virtualKey) & 0x8000) != 0);
        _releasePosted = false;
        _generation++;
        _hook = SetWindowsHookEx(WhKeyboardLl, _proc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        _capturing = true;
    }

    public void Cancel()
    {
        bool wasCapturing = _capturing;
        End();
        if (wasCapturing)
        {
            Cancelled?.Invoke();
        }
    }

    public void Dispose() => End();

    private void End()
    {
        _capturing = false;
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0 || !_capturing)
        {
            return CallNextHookEx(_hook, code, wParam, lParam);
        }

        var data = Marshal.PtrToStructure<KeyboardHookStruct>(lParam);
        int virtualKey = (int)data.vkCode;
        bool down = (data.flags & LlkhfUp) == 0;
        bool altDown = (data.flags & LlkhfAltDown) != 0;

        bool committed = _tracker.Apply(virtualKey, down, altDown, out HotkeyGesture? gesture, out bool cancel);
        if (committed)
        {
            Complete(cancel ? null : gesture);
        }
        else if (!_releasePosted && _tracker.IsFinished && _tracker.IsReleased)
        {
            _releasePosted = true;
            int generation = _generation;
            _post(() =>
            {
                if (generation == _generation)
                {
                    End();
                }
            });
        }

        return (IntPtr)1;
    }

    private void Complete(HotkeyGesture? gesture)
    {
        int generation = _generation;
        _post(() =>
        {
            if (generation != _generation || !_capturing)
            {
                return;
            }

            if (gesture is null)
            {
                Cancelled?.Invoke();
            }
            else
            {
                Captured?.Invoke(gesture);
            }
        });

        // If a key-up never arrives, release the keyboard instead of swallowing keys indefinitely.
        _ = Task.Run(async () =>
        {
            await Task.Delay(2000);
            _post(() =>
            {
                if (generation == _generation && _tracker.IsFinished)
                {
                    End();
                }
            });
        });
    }

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookStruct
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr extra;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc proc, IntPtr module, uint threadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);
}
