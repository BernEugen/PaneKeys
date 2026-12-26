using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Xml.Linq;
using Microsoft.Win32;
using PaneKeys.Security;

namespace PaneKeys;

internal enum StartupChange
{
    Done,
    Cancelled,
    Failed
}

/// <summary>How the app starts at sign-in.</summary>
internal enum StartupMode
{
    Off,

    /// <summary>A Run key entry. No administrator rights, and no prompt to turn it on.</summary>
    Normal,

    /// <summary>A Task Scheduler task with "run with highest privileges". Windows skips the UAC prompt for it.</summary>
    Administrator
}

/// <summary>
/// Start at sign-in. The administrator task starts whatever file is at its path with full rights and no prompt,
/// so it is only offered when the app is in a <see cref="ProtectedFolder"/>. Creating or deleting the task needs
/// administrator rights, so a non-elevated app asks for them by relaunching itself with
/// <see cref="SetStartupArgument"/>. The portable edition never uses the task, which belongs to an installed copy.
/// </summary>
internal static class StartupRegistration
{
    public const string TrayArgument = "--tray";

    /// <summary>
    /// Used by the elevated helper launch: <c>--set-startup on</c> creates the administrator task and
    /// <c>--set-startup off</c> deletes it.
    /// </summary>
    public const string SetStartupArgument = "--set-startup";

    private const string TaskName = "PaneKeys";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Separate, so a portable copy does not change how an installed one starts.
    private static readonly string RunValueName = AppEdition.IsPortable ? "PaneKeys Portable" : "PaneKeys";

    private const int ErrorCancelled = 1223;

    public static string NeedsProtectedFolder { get; } = AppEdition.IsPortable
        ? "Starting as administrator needs the installed version. Other programs can replace a portable copy."
        : "Starting as administrator needs the app in Program Files, where other programs cannot replace it.";

    public static bool IsElevated { get; } = new WindowsPrincipal(WindowsIdentity.GetCurrent())
        .IsInRole(WindowsBuiltInRole.Administrator);

    /// <summary>Whether this copy may start as administrator without a prompt. Checked once per run.</summary>
    public static bool CanStartAsAdministrator => CanStart.Value;

    private static readonly Lazy<bool> CanStart = new(() => !AppEdition.IsPortable && ProtectedFolder.Contains(ExePath()));

    public static StartupMode CurrentMode() =>
        TaskExePath() is not null ? StartupMode.Administrator
        : RunKeyCommand() is not null ? StartupMode.Normal
        : StartupMode.Off;

    /// <summary>
    /// Changes how the app starts at sign-in. Only creating or deleting the administrator task needs
    /// administrator rights. When this process does not have them, Windows shows a UAC prompt for a short
    /// helper launch of this exe.
    /// </summary>
    public static StartupChange Request(StartupMode mode, out string? error)
    {
        error = null;
        bool wantTask = mode == StartupMode.Administrator;
        if (wantTask && !CanStartAsAdministrator)
        {
            error = NeedsProtectedFolder;
            return StartupChange.Failed;
        }

        if (wantTask || TaskExePath() is not null)
        {
            StartupChange change = IsElevated
                ? (SetTask(wantTask, out error) ? StartupChange.Done : StartupChange.Failed)
                : RunHelper(wantTask, out error);
            if (change != StartupChange.Done)
            {
                return change;
            }
        }

        // Here and not in the helper, which runs as another user when someone else's password was typed.
        SetRunKey(mode == StartupMode.Normal);
        return StartupChange.Done;
    }

    /// <summary>Creates or deletes the administrator task. Needs administrator rights.</summary>
    public static bool SetTask(bool enabled, out string? error)
    {
        error = null;
        try
        {
            if (enabled)
            {
                if (!CanStartAsAdministrator)
                {
                    error = NeedsProtectedFolder;
                    return false;
                }

                // Handed over in memory. A temporary file could be changed before Task Scheduler reads it.
                const int CreateOrUpdate = 6;
                const int InteractiveToken = 3;
                TaskFolder().RegisterTask(TaskName, TaskXml(), CreateOrUpdate, null, null, InteractiveToken, null);
            }
            else if (TaskExePath() is not null)
            {
                TaskFolder().DeleteTask(TaskName, 0);
            }

            return true;
        }
        catch (Exception ex)
        {
            error = "Task Scheduler: " + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Run at launch. Follows the app when it was moved, and turns an administrator task for a file that other
    /// programs can replace into a normal start. Leaves an entry for another copy that is still there alone, so
    /// running a development build does not change how the installed app starts.
    /// </summary>
    public static void RefreshAtLaunch()
    {
        if (TaskExePath() is { } taskExe)
        {
            if (ProtectedFolder.Contains(taskExe))
            {
                return;
            }

            if (!IsElevated)
            {
                AppLog.Write("The sign-in task starts a file that other programs can replace: " + taskExe);
                return;
            }

            StartupMode mode = CanStartAsAdministrator ? StartupMode.Administrator : StartupMode.Normal;
            AppLog.Write(Request(mode, out string? error) == StartupChange.Done
                ? $"The sign-in task pointed at {taskExe}, which other programs can replace. Start at sign-in is now: {mode}."
                : "Could not replace the sign-in task: " + error);
            return;
        }

        if (RunKeyCommand() is { } command && !File.Exists(ExeOf(command)))
        {
            SetRunKey(true);
        }
    }

    private static StartupChange RunHelper(bool enabled, out string? error)
    {
        error = null;
        try
        {
            using Process? helper = Process.Start(new ProcessStartInfo
            {
                FileName = ExePath(),
                Arguments = $"{SetStartupArgument} {(enabled ? "on" : "off")}",
                UseShellExecute = true,
                Verb = "runas"
            });

            if (helper is null)
            {
                error = "Windows did not start the helper.";
                return StartupChange.Failed;
            }

            if (!helper.WaitForExit(30000))
            {
                error = "The helper did not finish.";
                return StartupChange.Failed;
            }

            if (helper.ExitCode != 0)
            {
                error = "See app.log for the reason.";
                return StartupChange.Failed;
            }

            return StartupChange.Done;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return StartupChange.Cancelled;
        }
    }

    /// <summary>The file the administrator task starts, or null without a task.</summary>
    private static string? TaskExePath()
    {
        if (AppEdition.IsPortable)
        {
            return null;
        }

        try
        {
            string xml = TaskFolder().GetTask(TaskName).Xml;
            return XDocument.Parse(xml).Descendants().FirstOrDefault(node => node.Name.LocalName == "Command")?.Value ?? "";
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    private static dynamic TaskFolder()
    {
        // Task Scheduler's own class id, the same on every Windows version.
        Type type = Type.GetTypeFromCLSID(new Guid("0F87369F-A4E5-4CFC-BD3E-73E6154572DD"), throwOnError: true)!;
        dynamic service = Activator.CreateInstance(type)!;
        service.Connect();
        return service.GetFolder("\\");
    }

    private static string TaskXml()
    {
        string user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name);
        string exe = ExePath();
        string command = SecurityElement.Escape(exe);
        string directory = SecurityElement.Escape(Path.GetDirectoryName(exe) ?? "");
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Starts PaneKeys in the tray at sign-in, with administrator rights so it can move every window.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{user}</UserId>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{user}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{command}</Command>
                  <Arguments>{TrayArgument}</Arguments>
                  <WorkingDirectory>{directory}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    private static string? RunKeyCommand()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(RunValueName) is string value && !string.IsNullOrWhiteSpace(value) ? value : null;
    }

    private static void SetRunKey(bool enabled)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled)
        {
            key.SetValue(RunValueName, $"\"{ExePath()}\" {TrayArgument}", RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
    }

    /// <summary>The path at the start of a command line such as <c>"C:\App\App.exe" --tray</c>.</summary>
    private static string ExeOf(string command) =>
        command.StartsWith('"') ? command[1..].Split('"')[0] : command.Split(' ')[0];

    public static string ExePath() => Environment.ProcessPath
        ?? throw new InvalidOperationException("Could not find the path of PaneKeys.exe.");
}
