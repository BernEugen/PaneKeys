using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PaneKeys;

/// <summary>Switches the whole app between the colors in Themes/Light.xaml and Themes/Dark.xaml.</summary>
internal static class Theme
{
    private const int DwmUseImmersiveDarkMode = 20;

    private static bool _dark;

    public static void Apply(bool dark)
    {
        if (dark == _dark)
        {
            return;
        }

        _dark = dark;
        Application.Current.Resources.MergedDictionaries[0] = new ResourceDictionary
        {
            Source = new Uri($"Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative)
        };
        foreach (Window window in Application.Current.Windows)
        {
            ApplyTitleBar(window);
        }
    }

    /// <summary>Colors the title bar, which Windows draws. Call it once a window has its handle.</summary>
    public static void ApplyTitleBar(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle != IntPtr.Zero)
        {
            int dark = _dark ? 1 : 0;
            // Windows versions without a dark title bar return an error and keep the light one.
            _ = DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
