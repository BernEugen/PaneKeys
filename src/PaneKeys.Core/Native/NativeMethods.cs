using System.Runtime.InteropServices;
using System.Text;
using PaneKeys.Placement;

namespace PaneKeys.Native;

/// <summary>Win32 declarations used to read monitors and move top-level windows.</summary>
public static class NativeMethods
{
    public const int GaRoot = 2;
    public const int SwRestore = 9;
    public const uint SwpNoSize = 0x0001;
    public const uint SwpNoZOrder = 0x0004;
    public const uint SwpNoActivate = 0x0010;
    public const uint MonitorDefaultToNearest = 2;
    public const int DwmwaExtendedFrameBounds = 9;
    public const int DwmwaCloaked = 14;
    public const uint WmExitSizeMove = 0x0232;

    private static readonly HashSet<string> ExcludedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd"
    };

    public static bool TryEnablePerMonitorV2()
    {
        try
        {
            // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2
            return SetProcessDpiAwarenessContext(new IntPtr(-4));
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    public static bool IsEligible(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || !IsWindowVisible(hwnd))
        {
            return false;
        }

        IntPtr root = GetAncestor(hwnd, GaRoot);
        if (root != IntPtr.Zero)
        {
            hwnd = root;
        }

        if (IsCloaked(hwnd))
        {
            return false;
        }

        string className = GetClassName(hwnd);
        return !ExcludedClasses.Contains(className);
    }

    public static bool IsCloaked(IntPtr hwnd)
    {
        int hr = DwmGetWindowAttributeInt(hwnd, DwmwaCloaked, out int cloaked, sizeof(int));
        return hr == 0 && cloaked != 0;
    }

    public static string GetClassName(IntPtr hwnd)
    {
        var builder = new StringBuilder(256);
        _ = GetClassNameNative(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }

    public static string GetWindowTitle(IntPtr hwnd)
    {
        var builder = new StringBuilder(512);
        _ = GetWindowTextNative(hwnd, builder, builder.Capacity);
        string title = builder.ToString().ReplaceLineEndings(" ").Trim();
        return title.Length <= 80 ? title : title[..80];
    }

    public static bool TryGetWindowRect(IntPtr hwnd, out RectI rect)
    {
        if (!GetWindowRect(hwnd, out RECT raw))
        {
            rect = default;
            return false;
        }

        rect = raw.ToRect();
        return rect.Width > 0 && rect.Height > 0;
    }

    public static bool TryGetVisibleRect(IntPtr hwnd, RectI windowRect, out RectI visible)
    {
        int hr = DwmGetWindowAttribute(hwnd, DwmwaExtendedFrameBounds, out RECT raw, Marshal.SizeOf<RECT>());
        if (hr != 0)
        {
            visible = windowRect;
            return false;
        }

        visible = raw.ToRect();
        if (visible.Width <= 0 || visible.Height <= 0)
        {
            visible = windowRect;
            return false;
        }

        if (!FrameMargins.TryCreate(windowRect, visible, out _))
        {
            visible = windowRect;
            return false;
        }

        return true;
    }

    public static bool TryGetMonitor(IntPtr hwnd, out RectI monitor, out RectI work, out int scalePercent, out int dpi)
    {
        return TryGetMonitorInfo(
            MonitorFromWindow(hwnd, MonitorDefaultToNearest), out monitor, out work, out scalePercent, out dpi);
    }

    internal static bool TryGetMonitorInfo(
        IntPtr handle, out RectI monitor, out RectI work, out int scalePercent, out int dpi)
    {
        monitor = default;
        work = default;
        scalePercent = 100;
        dpi = 96;

        if (handle == IntPtr.Zero)
        {
            return false;
        }

        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(handle, ref info))
        {
            return false;
        }

        monitor = info.rcMonitor.ToRect();
        work = info.rcWork.ToRect();
        if (work.Width <= 0 || work.Height <= 0)
        {
            return false;
        }

        if (GetDpiForMonitor(handle, 0, out uint dpiX, out _) == 0 && dpiX > 0)
        {
            dpi = (int)dpiX;
            scalePercent = (int)Math.Round(dpiX * 100.0 / 96.0);
        }

        return true;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern bool IsZoomed(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern bool IsHungAppWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hwnd, int command);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(
        IntPtr hwnd,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    public static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    public const int SwShowMaximized = 3;
    public const int SwShowNoActivate = 4;

    /// <summary>
    /// The restored rectangle and show state of a window. Coordinates are workspace coordinates,
    /// so this is only for handing back to <see cref="TrySetPlacement"/> on the same window.
    /// </summary>
    public readonly record struct SavedPlacement(int ShowCommand, int Left, int Top, int Right, int Bottom)
    {
        public bool IsMaximized => ShowCommand == SwShowMaximized;
    }

    public static bool TryGetPlacement(IntPtr hwnd, out SavedPlacement saved)
    {
        var raw = new WindowPlacement { length = Marshal.SizeOf<WindowPlacement>() };
        if (!GetWindowPlacement(hwnd, ref raw))
        {
            saved = default;
            return false;
        }

        saved = new SavedPlacement(
            (int)raw.showCmd,
            raw.rcNormalPosition.Left,
            raw.rcNormalPosition.Top,
            raw.rcNormalPosition.Right,
            raw.rcNormalPosition.Bottom);
        return true;
    }

    /// <summary>
    /// Puts a window back to a saved placement. A minimized window comes back restored, not minimized,
    /// and a normal window is not activated.
    /// </summary>
    public static bool TrySetPlacement(IntPtr hwnd, SavedPlacement saved)
    {
        int show = saved.IsMaximized ? SwShowMaximized : SwShowNoActivate;

        var raw = new WindowPlacement
        {
            length = Marshal.SizeOf<WindowPlacement>(),
            flags = 0,
            showCmd = (uint)show,
            ptMinPosition = new POINT { X = -1, Y = -1 },
            ptMaxPosition = new POINT { X = -1, Y = -1 },
            rcNormalPosition = new RECT { Left = saved.Left, Top = saved.Top, Right = saved.Right, Bottom = saved.Bottom }
        };
        return SetWindowPlacement(hwnd, ref raw);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowPlacement(IntPtr hwnd, ref WindowPlacement placement);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPlacement(IntPtr hwnd, ref WindowPlacement placement);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public int length;
        public uint flags;
        public uint showCmd;
        public POINT ptMinPosition;
        public POINT ptMaxPosition;
        public RECT rcNormalPosition;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll", EntryPoint = "GetWindowRect", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
    private static extern int GetClassNameNative(IntPtr hwnd, StringBuilder name, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetWindowTextW")]
    private static extern int GetWindowTextNative(IntPtr hwnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT rect, int size);

    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static extern int DwmGetWindowAttributeInt(IntPtr hwnd, int attribute, out int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly RectI ToRect() => new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }
}
