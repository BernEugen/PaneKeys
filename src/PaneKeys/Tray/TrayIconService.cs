using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using Application = System.Windows.Application;
using WinForms = System.Windows.Forms;

namespace PaneKeys.Tray;

internal sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notify;
    private readonly WinForms.ContextMenuStrip _menu;
    private readonly WinForms.ToolStripMenuItem _open;
    private readonly WinForms.ToolStripMenuItem _exit;
    private readonly Icon _icon;
    private bool _balloonShown;

    public TrayIconService()
    {
        // Running as administrator, Windows drops Explorer's "TaskbarCreated" broadcast, so the icon
        // would not come back after Explorer restarts. Let that one message through.
        _ = ChangeWindowMessageFilter(RegisterWindowMessage("TaskbarCreated"), MsgfltAdd);

        _icon = LoadIcon();
        _open = new WinForms.ToolStripMenuItem("Open");
        _exit = new WinForms.ToolStripMenuItem("Exit");
        _open.Click += (_, _) => OpenRequested?.Invoke();
        _exit.Click += (_, _) => ExitRequested?.Invoke();

        _menu = new WinForms.ContextMenuStrip();
        _menu.Items.Add(_open);
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add(_exit);

        _notify = new WinForms.NotifyIcon
        {
            Icon = _icon,
            Text = "PaneKeys",
            Visible = false,
            ContextMenuStrip = _menu
        };
        _notify.MouseUp += (_, args) =>
        {
            if (args.Button == WinForms.MouseButtons.Left)
            {
                OpenRequested?.Invoke();
            }
        };
    }

    public event Action? OpenRequested;

    public event Action? ExitRequested;

    /// <param name="announce">False skips the one-time balloon, for example when starting at sign-in.</param>
    public void ShowInTray(bool announce = true)
    {
        _notify.Visible = true;
        if (_balloonShown || !announce)
        {
            return;
        }

        _balloonShown = true;
        _notify.ShowBalloonTip(
            2500,
            "PaneKeys",
            "The app is in the tray and shortcuts still work.",
            WinForms.ToolTipIcon.Info);
    }

    public void HideIcon()
    {
        _notify.Visible = false;
    }

    public void Dispose()
    {
        _notify.Visible = false;
        _notify.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }

    /// <summary>
    /// The picture drawn for the tray's own size. The exe's icon is always 32 pixels, and shrinking it looks blurry.
    /// </summary>
    private static Icon LoadIcon()
    {
        using Stream stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/App.ico")).Stream;
        return new Icon(stream, WinForms.SystemInformation.SmallIconSize);
    }

    private const uint MsgfltAdd = 1;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    private static extern bool ChangeWindowMessageFilter(uint message, uint flag);
}
