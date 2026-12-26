using System.Windows;
using System.Windows.Threading;

namespace PaneKeys;

public partial class App : Application
{
    private SingleInstance? _instance;

    private void OnStartup(object sender, StartupEventArgs e)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        if (e.Args.Contains(QuitArgument, StringComparer.OrdinalIgnoreCase))
        {
            SingleInstance.QuitThisProgram(StartupRegistration.ExePath());
            Shutdown();
            return;
        }

        if (TryRunStartupHelper(e.Args, out int exitCode))
        {
            Shutdown(exitCode);
            return;
        }

        if (AppEdition.IsPortable && !AppEdition.CanWriteData())
        {
            MessageBox.Show(
                "PaneKeys cannot save its settings in this folder:\n\n" + AppEdition.DataFolder +
                "\n\nMove the PaneKeys folder to a place you can change, such as Documents, and start it again.",
                AppInfo.Name);
            Shutdown(1);
            return;
        }

        AppLog.Write(
            "Starting PaneKeys " + GetType().Assembly.GetName().Version +
            (AppEdition.IsPortable ? " portable" : "") +
            (StartupRegistration.IsElevated ? " as administrator" : ""));

        try
        {
            WaitForPreviousCopy(e.Args);
            if (!SingleInstance.TryStart(out SingleInstance? instance) || instance is null)
            {
                AppLog.Write("Another instance is already running. Signaling it to open.");
                Shutdown();
                return;
            }

            _instance = instance;
            var window = new MainWindow();
            MainWindow = window;
            instance.ShowRequested += () =>
            {
                if (!window.Dispatcher.HasShutdownStarted)
                {
                    window.Dispatcher.BeginInvoke(window.BringToFront);
                }
            };
            instance.QuitRequested += () =>
            {
                if (!window.Dispatcher.HasShutdownStarted)
                {
                    window.Dispatcher.BeginInvoke(window.ExitApp);
                }
            };
            window.Closed += (_, _) => _instance?.Dispose();
            SessionEnding += (_, _) => window.PrepareForSessionEnd();
            ShutdownMode = ShutdownMode.OnMainWindowClose;

            try
            {
                StartupRegistration.RefreshAtLaunch();
            }
            catch (Exception ex)
            {
                AppLog.Write("Could not refresh the sign-in entry: " + ex.Message);
            }

            if (e.Args.Contains(StartupRegistration.TrayArgument, StringComparer.OrdinalIgnoreCase))
            {
                window.StartInTray();
            }
            else
            {
                window.Show();
            }
        }
        catch (Exception ex)
        {
            AppLog.Write(ex.ToString());
            MessageBox.Show(ex.Message, "PaneKeys");
            Shutdown();
        }
    }

    /// <summary>Launch argument for Restart as administrator: the id of the copy that is quitting.</summary>
    public const string AfterArgument = "--after";

    /// <summary>Used by the installer: quits the copies that run from this file, then exits.</summary>
    public const string QuitArgument = "--quit";

    /// <summary>
    /// <c>--set-startup on|off</c> is the short elevated launch that the administrator checkbox asks for.
    /// It changes the task, then exits without a window. Exit code 0 means it worked.
    /// </summary>
    private static bool TryRunStartupHelper(string[] args, out int exitCode)
    {
        exitCode = 0;
        int index = Array.FindIndex(args, arg => arg.Equals(StartupRegistration.SetStartupArgument, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return false;
        }

        bool enabled = index + 1 < args.Length && args[index + 1].Equals("on", StringComparison.OrdinalIgnoreCase);
        if (!StartupRegistration.SetTask(enabled, out string? error))
        {
            AppLog.Write("Sign-in helper failed: " + error);
            exitCode = 1;
        }

        return true;
    }

    /// <summary>After Restart as administrator, waits for the old copy to let go of the shortcuts.</summary>
    private static void WaitForPreviousCopy(string[] args)
    {
        int index = Array.FindIndex(args, arg => arg.Equals(AfterArgument, StringComparison.OrdinalIgnoreCase));
        if (index < 0 || index + 1 >= args.Length || !int.TryParse(args[index + 1], out int processId))
        {
            return;
        }

        try
        {
            using var previous = System.Diagnostics.Process.GetProcessById(processId);
            previous.WaitForExit(10000);
        }
        catch (ArgumentException)
        {
            // Already gone.
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Write(e.Exception.ToString());
        MessageBox.Show(e.Exception.Message, "PaneKeys");
        e.Handled = true;
    }
}
