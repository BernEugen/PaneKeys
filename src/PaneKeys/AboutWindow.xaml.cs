using System.Diagnostics;
using System.Windows;

namespace PaneKeys;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = "Version " + AppInfo.Version + (AppEdition.IsPortable ? " (portable)" : "");
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Theme.ApplyTitleBar(this);
    }

    private void Repository_Click(object sender, RoutedEventArgs e) => OpenInExplorer(AppInfo.RepositoryUrl);

    private void LogFolder_Click(object sender, RoutedEventArgs e) => OpenInExplorer(AppLog.DirectoryPath);

    /// <summary>
    /// Goes through Explorer, which already runs without administrator rights. Starting the link directly
    /// would start the browser as administrator when this app runs as administrator.
    /// </summary>
    private static void OpenInExplorer(string target)
    {
        try
        {
            Process.Start("explorer.exe", [target])?.Dispose();
        }
        catch (Exception ex)
        {
            AppLog.Write($"Could not open {target}: {ex.Message}");
        }
    }
}
