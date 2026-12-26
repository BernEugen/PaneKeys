using System.IO;
using System.Runtime.InteropServices;

namespace PaneKeys;

/// <summary>
/// The installed or the portable edition. It is fixed when the app is built (<c>-p:Portable=true</c>), so a missing
/// or extra file cannot switch a copy from one to the other.
/// </summary>
internal static class AppEdition
{
    public static bool IsPortable { get; } =
#if PORTABLE
        true;
#else
        false;
#endif

    private static string ProgramFolder => Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    /// <summary>
    /// Holds config.json and app.log. The portable edition keeps them in <c>data</c> beside the program, apart from
    /// the program files, so an update can replace those and leave the settings.
    /// </summary>
    public static string DataFolder { get; } = IsPortable
        ? Path.Combine(ProgramFolder, "data")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PaneKeys");

    /// <summary>
    /// Opening the exe inside the zip makes Explorer unpack only that file, and WPF then fails without its native
    /// files beside it. This runs before WPF loads and says what to do instead.
    /// </summary>
    public static void ExitIfNotExtracted()
    {
        if (IsPortable && !File.Exists(Path.Combine(ProgramFolder, "wpfgfx_cor3.dll")))
        {
            const uint IconWarning = 0x30;
            MessageBoxW(0, "Some of PaneKeys' files are missing. Extract the whole zip to a folder first, then start PaneKeys.exe from there.", "PaneKeys", IconWarning);
            Environment.Exit(1);
        }
    }

    /// <summary>Whether settings can be saved. A portable copy may be in a folder that only administrators can change.</summary>
    public static bool CanWriteData()
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            string probe = Path.Combine(DataFolder, $"write-test-{Environment.ProcessId}.tmp");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint owner, string text, string caption, uint type);
}
