using System.IO;

namespace PaneKeys;

internal static class AppLog
{
    /// <summary>Holds app.log and config.json.</summary>
    public static readonly string DirectoryPath = AppEdition.DataFolder;

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            string path = Path.Combine(DirectoryPath, "app.log");
            var info = new FileInfo(path);
            if (info.Exists && info.Length > 512 * 1024)
            {
                File.Delete(path);
            }

            File.AppendAllText(path, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch
        {
            // Logging must not take the app down.
        }
    }
}
