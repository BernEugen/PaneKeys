using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace PaneKeys;

/// <summary>
/// One process owns the global shortcuts. A second launch asks the first one to show its window.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\PaneKeys.v1.Mutex";
    private const string EventName = @"Local\PaneKeys.v1.Show";
    private const string QuitEventName = @"Local\PaneKeys.v1.Quit";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _show;
    private readonly EventWaitHandle _quit;
    private readonly Thread _waiter;
    private volatile bool _stop;

    private SingleInstance(Mutex mutex, EventWaitHandle show)
    {
        _mutex = mutex;
        _show = show;
        _quit = SharedHandles.CreateEvent(QuitEventName);
        _waiter = new Thread(WaitLoop)
        {
            IsBackground = true,
            Name = "PaneKeys.Show"
        };
        _waiter.Start();
    }

    public event Action? ShowRequested;

    /// <summary>The installer is about to replace or remove this copy.</summary>
    public event Action? QuitRequested;

    /// <summary>
    /// <c>--quit</c>: ends the copies that run from this same file, so the file can be replaced. The copy in this
    /// session saves and quits by itself. One that does not, or that another user started, is ended.
    /// </summary>
    public static void QuitThisProgram(string exePath)
    {
        List<Process> running = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exePath))
            .Where(process => process.Id != Environment.ProcessId && RunsFrom(process, exePath))
            .ToList();
        if (running.Count == 0)
        {
            return;
        }

        using EventWaitHandle quit = SharedHandles.CreateEvent(QuitEventName);
        int session = Process.GetCurrentProcess().SessionId;
        if (running.Any(process => process.SessionId == session))
        {
            // Otherwise a copy from another folder, such as a portable one, would take the signal.
            quit.Set();
        }

        DateTime deadline = DateTime.UtcNow.AddSeconds(5);
        foreach (Process process in running)
        {
            using (process)
            {
                try
                {
                    int left = Math.Max(0, (int)(deadline - DateTime.UtcNow).TotalMilliseconds);
                    if (!process.WaitForExit(left))
                    {
                        process.Kill();
                        process.WaitForExit(5000);
                    }
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
                {
                    AppLog.Write("Could not end a running copy: " + ex.Message);
                }
            }
        }

        // Nobody may have taken it. Left set, it would quit the next copy that starts while a handle is open.
        quit.Reset();
    }

    private static bool RunsFrom(Process process, string exePath)
    {
        try
        {
            return string.Equals(process.MainModule?.FileName, exePath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // Runs with higher rights, or is already gone.
            return false;
        }
    }

    public static bool TryStart(out SingleInstance? instance)
    {
        EventWaitHandle show = SharedHandles.CreateEvent(EventName);
        Mutex mutex = SharedHandles.CreateMutex(MutexName);
        bool owned;
        try
        {
            owned = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            owned = true;
        }

        if (!owned)
        {
            try
            {
                show.Set();
            }
            catch (ObjectDisposedException)
            {
                // The named event disappeared with the other process.
            }

            show.Dispose();
            mutex.Dispose();
            instance = null;
            return false;
        }

        instance = new SingleInstance(mutex, show);
        return true;
    }

    public void Dispose()
    {
        _stop = true;
        try
        {
            _show.Set();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed.
        }

        _show.Dispose();
        _quit.Dispose();
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // The mutex was not owned. Process exit still releases it.
        }

        _mutex.Dispose();
    }

    private void WaitLoop()
    {
        try
        {
            WaitHandle[] signals = [_show, _quit];
            while (true)
            {
                int signal = WaitHandle.WaitAny(signals);
                if (_stop)
                {
                    break;
                }

                (signal == 0 ? ShowRequested : QuitRequested)?.Invoke();
            }
        }
        catch (ObjectDisposedException)
        {
            // Shutdown closed the event while this thread was waiting.
        }
    }
}
