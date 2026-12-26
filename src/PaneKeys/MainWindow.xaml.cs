using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PaneKeys.Configuration;
using PaneKeys.Input;
using PaneKeys.Models;
using PaneKeys.Native;
using PaneKeys.Tray;
using PaneKeys.ViewModels;

namespace PaneKeys;

public partial class MainWindow : Window
{
    private const string ShortcutFileFilter = "Shortcuts (*.json)|*.json";

    private readonly HotkeyService _hotkeys = new();
    private readonly ShortcutCapture _capture;
    private readonly TrayIconService _tray = new();
    private readonly WindowPlacementService _placement = new();
    private readonly MainViewModel _model;
    private ShortcutItemViewModel? _recordingItem;
    private IntPtr _hwnd;
    private bool _exiting;

    public MainWindow()
    {
        InitializeComponent();
        // BeginInvoke runs after the hook returns. Unhooking on the hook stack deadlocks.
        _capture = new ShortcutCapture(action => Dispatcher.BeginInvoke(action));
        _model = new MainViewModel(new ConfigStore(System.IO.Path.Combine(AppEdition.DataFolder, "config.json")), _hotkeys, _placement);
        DataContext = _model;
        Theme.Apply(_model.ColorSettings.Dark);
        _model.ColorSettings.Changed += () => Theme.Apply(_model.ColorSettings.Dark);
        // The card has no element until the list has been laid out.
        _model.CardAdded += card => Dispatcher.BeginInvoke(
            () => FindElement(this, card)?.BringIntoView(), DispatcherPriority.Loaded);
        _hotkeys.Pressed += _model.Execute;
        _capture.Captured += OnShortcutCaptured;
        _capture.Cancelled += OnShortcutCancelled;
        _tray.OpenRequested += BringToFront;
        _tray.ExitRequested += ExitApp;
    }

    private static FrameworkElement? FindElement(DependencyObject parent, object dataContext)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);
            if (child is FrameworkElement element && ReferenceEquals(element.DataContext, dataContext))
            {
                return element;
            }

            if (FindElement(child, dataContext) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    public void BringToFront()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.SetForegroundWindow(_hwnd);
        }

        _tray.HideIcon();
    }

    /// <summary>
    /// Starts with only the tray icon. The window handle is still created, because the
    /// global shortcuts are registered on it.
    /// </summary>
    public void StartInTray()
    {
        ShowInTaskbar = false;
        new WindowInteropHelper(this).EnsureHandle();
        _tray.ShowInTray(announce: false);
    }

    /// <summary>Really quits, instead of the close button's hide-to-tray.</summary>
    public void ExitApp()
    {
        _exiting = true;
        Close();
    }

    /// <summary>Lets sign-out and shutdown close the window instead of hiding it.</summary>
    public void PrepareForSessionEnd()
    {
        _exiting = true;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Not PresentationSource.FromVisual: it is still null when --tray creates the handle without
        // showing the window, which left the shortcuts unregistered after an automatic start.
        HwndSource? source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        if (source is null)
        {
            AppLog.Write("No window handle, so the shortcuts were not registered.");
            return;
        }

        _hwnd = source.Handle;
        Theme.ApplyTitleBar(this);
        _hotkeys.Attach(source);
        _model.Rebind();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized)
        {
            // Hide after the minimize transition. Doing it inside this call can fight the window manager.
            Dispatcher.BeginInvoke(() =>
            {
                if (WindowState == WindowState.Minimized)
                {
                    HideToTray();
                }
            });
        }
    }

    private void About_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private void HideToTray()
    {
        _capture.Cancel();
        ShowInTaskbar = false;
        Hide();
        _tray.ShowInTray();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exiting && !Dispatcher.HasShutdownStarted)
        {
            // The close button hides to the tray so the shortcuts keep working. Exit in the tray menu quits.
            e.Cancel = true;
            try
            {
                _model.Flush();
            }
            catch (Exception ex)
            {
                AppLog.Write(ex.ToString());
            }

            HideToTray();
            return;
        }

        try
        {
            _capture.Cancel();
            _model.Flush();
        }
        catch (Exception ex)
        {
            AppLog.Write(ex.ToString());
        }

        _hotkeys.Dispose();
        _capture.Dispose();
        _tray.Dispose();
        base.OnClosing(e);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        _capture.Cancel();
        if (_model.HasNoItems)
        {
            _model.Report("There are no shortcuts to export.");
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export shortcuts",
            Filter = ShortcutFileFilter,
            FileName = $"{AppInfo.Name} shortcuts {DateTime.Now:yyyy-MM-dd}.json"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _model.Export(dialog.FileName);
        }
        catch (Exception ex)
        {
            AppLog.Write(ex.ToString());
            _model.Report("Could not export the shortcuts. " + ex.Message);
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        _capture.Cancel();
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Import shortcuts", Filter = ShortcutFileFilter };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            AppConfig imported = ShortcutFile.Read(dialog.FileName);
            string question = _model.HasNoItems
                ? $"Import {MainViewModel.Count(imported.Items.Count)} from this file?"
                : $"Replace your {MainViewModel.Count(_model.Items.Count)} and groups with " +
                  $"{MainViewModel.Count(imported.Items.Count)} from this file?\n\n" +
                  "Your current ones are saved to a file first, so you can import them again.";
            if (MessageBox.Show(this, question, "Import shortcuts", MessageBoxButton.OKCancel, MessageBoxImage.Question)
                == MessageBoxResult.OK)
            {
                _model.Import(imported);
            }
        }
        catch (Exception ex)
        {
            AppLog.Write(ex.ToString());
            _model.Report("Could not import the shortcuts. " + ex.Message);
        }
    }

    private void RestartElevated_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _model.Flush();
            using var started = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = StartupRegistration.ExePath(),
                Arguments = $"{App.AfterArgument} {Environment.ProcessId}",
                UseShellExecute = true,
                Verb = "runas"
            });
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            _model.Report("Still running without administrator rights, because the prompt was cancelled.");
            return;
        }
        catch (Exception ex)
        {
            _model.Report("Could not restart as administrator. " + ex.Message);
            AppLog.Write(ex.ToString());
            return;
        }

        // The new copy waits for this one to exit before it registers the shortcuts.
        ExitApp();
    }

    private void RecordHotkey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ShortcutItemViewModel item })
        {
            return;
        }

        try
        {
            _capture.Begin();
        }
        catch (Win32Exception ex)
        {
            _model.Report("Could not listen for a shortcut. " + ex.Message);
            AppLog.Write(ex.ToString());
            return;
        }

        foreach (ShortcutItemViewModel other in _model.Items)
        {
            other.SetRecording(ReferenceEquals(other, item));
        }

        _recordingItem = item;
    }

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_recordingItem is null || e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        var button = FindAncestor<Button>(source);
        if (button?.Tag as string == "record" && ReferenceEquals(button.DataContext, _recordingItem))
        {
            return;
        }

        _capture.Cancel();
    }

    private void OnShortcutCaptured(HotkeyGesture gesture)
    {
        if (_recordingItem is null)
        {
            return;
        }

        ShortcutItemViewModel item = _recordingItem;
        _recordingItem = null;
        item.SetRecording(false);
        if (!gesture.IsValid)
        {
            _model.Report("Use Win, Ctrl, Alt, or Shift together with a key.");
            return;
        }

        item.SetHotkey(gesture);
    }

    private void OnShortcutCancelled()
    {
        _recordingItem?.SetRecording(false);
        _recordingItem = null;
    }

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null)
        {
            if (node is T match)
            {
                return match;
            }

            node = VisualTreeHelper.GetParent(node);
        }

        return null;
    }
}
