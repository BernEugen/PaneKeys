using System.Runtime.InteropServices;
using PaneKeys.Placement;

namespace PaneKeys.Native;

/// <summary>
/// Sets a window rectangle in physical pixels, also where two monitors with different scaling meet.
/// </summary>
/// <remarks>
/// The invisible frame of a window at a monitor's edge reaches a few pixels onto the next monitor.
/// Windows converts coordinates for apps that are not per-monitor DPI aware, and it converts each corner
/// with the scale of the monitor under that corner. With 100% beside 150%, a height of 620 became 935.
/// Such a move is made in the app's own units instead, so nothing is converted.
/// </remarks>
internal static class WindowMover
{
    private const uint MonitorDefaultToNull = 0;
    private const uint MonitorDefaultToNearest = 2;
    private const int DpiAwarenessPerMonitor = 2;

    public static bool Move(IntPtr hwnd, RectI target, bool resize = true)
    {
        if (!TryGetHome(hwnd, target, out RectI home, out int homeDpi))
        {
            return Set(hwnd, target, resize);
        }

        // The app's own units can only be read reliably while the whole window is on one monitor.
        if (!NativeMethods.TryGetWindowRect(hwnd, out RectI now) || !Contains(home, now))
        {
            if (!Set(hwnd, Inside(home, target), resize) || !NativeMethods.TryGetWindowRect(hwnd, out now))
            {
                return false;
            }
        }

        double units = (double)GetDpiForWindow(hwnd) / homeDpi;
        IntPtr previous = SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(hwnd));
        try
        {
            return NativeMethods.TryGetWindowRect(hwnd, out RectI own)
                && Set(
                    hwnd,
                    new RectI(
                        own.X + ToOwn(target.X - now.X),
                        own.Y + ToOwn(target.Y - now.Y),
                        ToOwn(target.Width),
                        ToOwn(target.Height)),
                    resize);
        }
        finally
        {
            SetThreadDpiAwarenessContext(previous);
        }

        int ToOwn(int pixels) => (int)Math.Round(pixels * units);
    }

    /// <summary>False when no part of the rectangle is on a connected monitor.</summary>
    public static bool IsOnAnyMonitor(RectI rect)
    {
        RECT raw = ToRaw(rect);
        return MonitorFromRect(ref raw, MonitorDefaultToNull) != IntPtr.Zero;
    }

    /// <summary>
    /// Finds the monitor that holds most of the target. True only when the conversion would go wrong:
    /// the app is not per-monitor aware, and a corner is on a monitor with another scale.
    /// </summary>
    private static bool TryGetHome(IntPtr hwnd, RectI target, out RectI home, out int homeDpi)
    {
        home = default;
        homeDpi = 0;
        if (GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(hwnd)) >= DpiAwarenessPerMonitor)
        {
            return false;
        }

        RECT raw = ToRaw(target);
        IntPtr monitor = MonitorFromRect(ref raw, MonitorDefaultToNearest);
        if (!NativeMethods.TryGetMonitorInfo(monitor, out home, out _, out _, out homeDpi))
        {
            return false;
        }

        foreach ((int x, int y) in new[]
                 {
                     (target.X, target.Y),
                     (target.Right - 1, target.Y),
                     (target.X, target.Bottom - 1),
                     (target.Right - 1, target.Bottom - 1)
                 })
        {
            IntPtr corner = MonitorFromPoint(new POINT { X = x, Y = y }, MonitorDefaultToNull);
            if (corner != IntPtr.Zero
                && corner != monitor
                && NativeMethods.TryGetMonitorInfo(corner, out _, out _, out _, out int dpi)
                && dpi != homeDpi)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(RectI outer, RectI inner) =>
        inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

    private static RectI Inside(RectI area, RectI rect)
    {
        int width = Math.Min(rect.Width, area.Width);
        int height = Math.Min(rect.Height, area.Height);
        return new RectI(
            Math.Clamp(rect.X, area.X, area.Right - width),
            Math.Clamp(rect.Y, area.Y, area.Bottom - height),
            width,
            height);
    }

    private static bool Set(IntPtr hwnd, RectI rect, bool resize) => NativeMethods.SetWindowPos(
        hwnd,
        IntPtr.Zero,
        rect.X,
        rect.Y,
        rect.Width,
        rect.Height,
        NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate | (resize ? 0 : NativeMethods.SwpNoSize));

    private static RECT ToRaw(RectI rect) =>
        new() { Left = rect.X, Top = rect.Y, Right = rect.Right, Bottom = rect.Bottom };

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref RECT rect, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int GetAwarenessFromDpiAwarenessContext(IntPtr context);

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
