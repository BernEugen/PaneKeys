<div align="center">

<img src="assets/icon.svg" width="76" alt="">

# PaneKeys

**Put the active window exactly where you want it with one keyboard shortcut.**

Free and open source · Windows 10 & 11 (x64) · Works offline

**[↓ Download PaneKeys](https://github.com/BernEugen/PaneKeys/releases/latest)** &nbsp; · &nbsp; [User guide](docs/app.md) &nbsp; · &nbsp; [Report a bug](https://github.com/BernEugen/PaneKeys/issues)

</div>

<p align="center">
  <img src="docs/images/demo.gif" width="97%" alt="Shortcuts center an Explorer window, grow and shrink it, move it around the corners of the screen, then put a second window beside it. The keys are shown below.">
</p>

<p align="center">
  <img src="docs/images/main-light.png" width="48%" alt="The default shortcuts in the light theme, with the Grow, shrink, undo group open">
  <img src="docs/images/main-dark.png" width="48%" alt="The same window in the dark theme">
</p>

## Try it on your browser

Open PaneKeys, switch back to your browser and press <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>C</kbd>. Your browser moves to the **center** and takes up most of the screen. Prefer the way it was? Keep <kbd>Win</kbd> and <kbd>Alt</kbd> down and tap <kbd>Backspace</kbd>.

Undo follows your last move, even if you've switched windows.

| Press | What happens |
| --- | --- |
| <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>C</kbd> | **Center** the window at 70 × 80% of the screen. |
| <kbd>Win</kbd> + <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>↑</kbd> <kbd>↓</kbd> <kbd>←</kbd> <kbd>→</kbd> | **Move** the window to that edge without resizing it. |
| <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>=</kbd> | **Grow** by 5% while keeping the same proportions. |
| <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>-</kbd> | **Shrink** by the same step. |
| <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>Backspace</kbd> | **Undo** the last move. |

Use two edge shortcuts in a row to put a window in a corner.

A window against an edge stays there as it grows or shrinks. Hold the grow or shrink shortcut until the size feels right. The whole adjustment counts as one move, so a single undo brings you back. You can step back through **20 moves**.

Want four windows in a **2 × 2 grid**? Add a **Fill a corner** shortcut for each corner. One press makes the active window a quarter of the screen and puts it in place. For halves, thirds or any other share, use **Resize and place** with **Percent of screen**.

**Using several monitors?** Resizing and moving keep a window on the monitor where you see it, even when your monitors use different scaling.

## Make it yours

Want to keep your notes on the right while you read? Give that move a shortcut.

1. Click **Add shortcut** and name it **Notes, right side**.
2. Click the shortcut button and press a combination you like.
3. Choose **Resize and place**, enter 900 × 800, and set **Horizontal** to **Right** and **Vertical** to **Center**. Switch to your notes and try it.

The window takes that size at the right side of the screen. The name is a reminder for you. The same keys work on any active window.

PaneKeys saves changes automatically and flags shortcuts another app already uses. You can customize all eight defaults, organize up to **50 shortcuts** by color, and export your setup to another PC.

## Choose a download

Both downloads include .NET. Pick one from the **[latest release](https://github.com/BernEugen/PaneKeys/releases/latest)**.

| | Installer | Portable |
| --- | --- | --- |
| **File** | `PaneKeys-Setup-<version>.exe` | `PaneKeys-Portable-<version>.zip` |
| **Get started** | Run the installer and approve the administrator prompt. | Extract the whole ZIP and run `PaneKeys.exe`. |
| **Open again** | From the Start menu | From the extracted folder |
| **Settings and log** | `%AppData%\PaneKeys` | `data` beside the app |
| **Update** | Run the new installer. | Exit PaneKeys, replace the program files and keep `data`. |

> [!NOTE]
> PaneKeys is not signed with a paid certificate, so Windows may show a warning. Download it only from the release page above and check the file as described below. If the check passes, choose **More info**, then **Run anyway**.

<details>
<summary><strong>How to check your download</strong></summary>

Open PowerShell in your download folder. Use the exact filename you downloaded.

```powershell
Get-FileHash .\PaneKeys-Setup-1.0.0.exe -Algorithm SHA256
```

Compare the full hash with the line for that file in `SHA256SUMS.txt` on the release page. If they differ, don't run the file.

</details>

## Good to know

<details>
<summary><strong>Where did PaneKeys go when I closed it?</strong></summary>

Closing or minimizing the window leaves your shortcuts active. Open PaneKeys from the system tray, or right-click its icon and choose <strong>Exit</strong> to quit. To launch it when you sign in, open <strong>Details</strong> and select <strong>Start with Windows</strong>.

</details>

<details>
<summary><strong>What if my monitors use different scaling?</strong></summary>

Choose **Physical pixels** for exact pixel dimensions. Choose **Ignore scaling** for a similar apparent size across displays. At 150% scaling, that turns a 1600 × 1000 preset into 2400 × 1500 pixels. If a window is too wide for the usable screen, PaneKeys lines it up with the left edge. If it is too tall, it starts at the top, so you can still reach its title bar.

</details>

<details>
<summary><strong>Why won't a particular window move or resize?</strong></summary>

Some games and dialogs have a fixed size or enforce their own limits. If the other app runs as administrator, PaneKeys has to run as administrator too. See [Running as administrator](docs/app.md#running-as-administrator) for details.

</details>

<details>
<summary><strong>How does this compare with PowerToys FancyZones?</strong></summary>

[FancyZones](https://learn.microsoft.com/windows/powertoys/fancyzones) lets you design a layout and move windows between zones. With PaneKeys, each shortcut describes a move. For example, you can center a window at its current size, grow it a few steps, then undo the adjustment.

</details>

<details>
<summary><strong>What stays on my PC?</strong></summary>

PaneKeys keeps your settings and a small log locally. It makes no internet connections and sends no telemetry. Uninstalling leaves your settings in place.

</details>

## Build from source

On Windows, install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and run this from the project folder.

```powershell
dotnet run --project src/PaneKeys
```

To build the installer and portable ZIP in `dist`, install Inno Setup 6 and run the release script.

```powershell
winget install JRSoftware.InnoSetup
powershell -ExecutionPolicy Bypass -File build-release.ps1
```

The [project map](docs/development.md#project-map) explains where to find the shortcut handling, window placement logic and settings code.

---

**Found a bug or have an idea?** [Open an issue](https://github.com/BernEugen/PaneKeys/issues). For window placement bugs, include your Windows version, monitor resolutions, scaling settings and the name of the affected app.

If PaneKeys saves you time, a ⭐ on GitHub helps other people find it.

Made by [BernEugen](https://github.com/BernEugen) · [MIT License](LICENSE)
