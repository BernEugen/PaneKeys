using System.Runtime.InteropServices;
using System.Windows.Threading;
using PaneKeys.Models;

namespace PaneKeys.Input;

/// <summary>
/// Repeats a step while a shortcut stays held. The first press is handled by the caller; this waits for the
/// delay, then runs the step at a fixed pace until a key is released or the step returns false.
/// The keys are read directly, because a registered hotkey reports only the press and never the release.
/// </summary>
internal sealed class HoldRepeater
{
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    // Between steps the keys are checked more often than the step runs, so a quick release and
    // press during the delay is not mistaken for one long hold.
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(20);

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = Poll };
    private HotkeyGesture? _gesture;
    private Func<bool>? _step;
    private long _nextStepAt;

    public HoldRepeater()
    {
        _timer.Tick += (_, _) => OnTick();
    }

    public void Start(HotkeyGesture gesture, int delayMs, Func<bool> step)
    {
        _gesture = gesture.Clone();
        _step = step;
        _nextStepAt = Environment.TickCount64 + delayMs;
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        _gesture = null;
        _step = null;
    }

    private void OnTick()
    {
        if (_gesture is null || _step is null || !IsHeld(_gesture))
        {
            Stop();
            return;
        }

        if (Environment.TickCount64 < _nextStepAt)
        {
            return;
        }

        if (!_step())
        {
            Stop();
            return;
        }

        // Counted from when this step was due, which keeps the pace even. A slow window skips ahead
        // to now, so it is not sent a burst to catch up.
        _nextStepAt = Math.Max(_nextStepAt + (long)Interval.TotalMilliseconds, Environment.TickCount64);
    }

    private static bool IsHeld(HotkeyGesture gesture) =>
        IsDown(gesture.VirtualKey)
        && (!gesture.Control || IsDown(0x11))
        && (!gesture.Alt || IsDown(0x12))
        && (!gesture.Shift || IsDown(0x10))
        && (!gesture.Windows || IsDown(0x5B) || IsDown(0x5C));

    private static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);
}
