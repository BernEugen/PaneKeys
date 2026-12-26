# PaneKeys developer guide

[User guide](app.md) · **Developer guide** · [Changelog](../CHANGELOG.md)

PaneKeys is a .NET 10 Windows desktop app. The WPF project owns the interface, global shortcuts and tray. The core project calculates window positions, talks to Windows and stores settings.

[Build](#build-and-run) · [Check](#manual-checks) · [Package](#build-the-downloads) · [Project map](#project-map) · [Placement](#window-placement) · [Configuration](#configuration-file) · [Startup](#administrator-startup)

## Build and run

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows. Run commands from the folder containing [PaneKeys.slnx](../PaneKeys.slnx).

Exit any running copy through the tray menu first. Windows can lock the executable during a build, and a second launch asks the existing copy to show its window. This also applies across installed, portable and elevated copies.

```powershell
dotnet build src/PaneKeys
dotnet run --project src/PaneKeys
```

The default Debug executable is `src/PaneKeys/bin/Debug/net10.0-windows/PaneKeys.exe`. It uses the installed .NET desktop runtime. Pass `--tray` to start hidden with shortcuts active.

> [!NOTE]
> A normal development build shares the installed app's settings in `%AppData%\PaneKeys`. Back up `config.json` before testing migrations or changing your shortcuts.

## Manual checks

For a change to placement or input, try these checks on Windows.

| Check | Expected result |
| --- | --- |
| Center a restored browser, then undo from another app | The browser returns to its original position. The foreground app doesn't move. |
| Use **Fill a corner** for each corner with four windows, one of them a terminal | The visible edges meet without gaps. Grow and Shrink keep each window in its corner. |
| Hold Grow in the lower-right corner, then undo once | The corner stays fixed. One undo reverses the whole hold. |
| Move a File Explorer window with a shortcut, close it and open Explorer again | It opens where the shortcut put it. At a screen edge, Explorer leaves a gap of a few pixels. |
| Move a window between displays at 100% and 150%, then run a 1000 × 600 preset on each | **Physical pixels** requests 1000 × 600 on both. **Ignore scaling** requests 1500 × 900 on the second. |
| Assign the same keys to two enabled cards | Both report the conflict. Turn one off and the other can register. |
| Export, change a card and import the export | The original card returns. The pre-import backup contains the changed card. |
| Launch the other edition while one is running | The existing window opens. **About** identifies the running edition. |

Check the release ZIP on a clean machine without a separately installed .NET runtime. Test sign-in in a separate session and verify both the tray icon and a working shortcut.

## Build the downloads

The [release script](../build-release.ps1) reads the version from [PaneKeys.csproj](../src/PaneKeys/PaneKeys.csproj). Install Inno Setup 6 for the installer. A portable-only build can skip that dependency. If you ran the portable copy from `dist`, move its `data` folder away first. The script stops instead of deleting those settings.

```powershell
winget install JRSoftware.InnoSetup
powershell -ExecutionPolicy Bypass -File build-release.ps1
```

| File in `dist` | How it's built |
| --- | --- |
| `PaneKeys-Setup-<version>.exe` | `Standalone=true` publishes a self-contained x64 app. [PaneKeys.iss](../installer/PaneKeys.iss) packages it for Program Files. |
| `PaneKeys-Portable-<version>.zip` | `Portable=true` also enables Standalone and defines `PORTABLE`. `AppEdition` selects local storage beside the executable. |
| `SHA256SUMS.txt` | The script hashes the current version's installer and ZIP if present. |

Append `-Only Installer` or `-Only Portable` to build one edition. The checksum file can still include an existing package of the other edition. Build both from the same revision before publishing.

Both packages include .NET and license files. Native WPF files stay beside the executable to avoid extracting them to a temporary directory at launch.

### Local installation and updates

To install the current source on this PC, run the following from the project folder. The [install script](../install.ps1) builds the installer, requests administrator approval and runs it silently.

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

The installer adds a Start menu entry and offers a desktop shortcut. During an update it sends `--quit` to the installed executable, allows five seconds for shutdown and ends that process if necessary. A portable copy in another folder stays open. Settings and startup preferences survive an update.

The final installer page can start PaneKeys through its existing elevated task. Uninstall removes the task and sign-in entries for signed-in users, keeping roaming settings. Compile the Inno Setup script with `/DTestDir=<folder>` for a separate test installer targeting a writable directory.

## Project map

Follow a shortcut from registration to the visible window.

1. `HotkeyService` registers the enabled combinations. `ShortcutCapture` handles recording and `ShortcutCatalog` checks for conflicts.
2. `MainViewModel.Execute` dispatches the selected action. `HoldRepeater` schedules subsequent Grow and Shrink steps.
3. [WindowPlacementService](../src/PaneKeys.Core/Native/WindowPlacementService.cs) reads the foreground window, monitor, frame and previous placement.
4. [PlacementMath](../src/PaneKeys.Core/Placement/PlacementMath.cs) computes the requested rectangle in physical pixels. [WindowMover](../src/PaneKeys.Core/Native/WindowMover.cs) applies the move.

| Change | Start here |
| --- | --- |
| Add an action | `ShortcutActionKind`, `OptionLists`, `MainWindow.xaml`, then `PlacementRequest` and `PlacementMath.Plan` for new geometry |
| Add an alignment or adjust scaling | `HorizontalPlacement`, `VerticalPlacement`, `SizeScaleMode`, `PlacementMath.Align`, `ToPhysicalSize` |
| Change which windows are eligible | `NativeMethods.IsEligible` |
| Change resize limits or repetition | `PlacementMath.Scale`, `PivotOf`, `ResizeSettingsViewModel`, `HoldRepeater`, `RepeatOnForeground` |
| Edit the window or tray | [MainWindow.xaml](../src/PaneKeys/MainWindow.xaml), `MainWindow.xaml.cs`, `TrayIconService` |
| Change themes or groups | `Themes/Light.xaml`, `Dark.xaml`, `Controls.xaml`, `Theme`, `CardShade`, `CardGrouping`, `GroupViewModel`, `MainViewModel.RebuildGroups` |
| Change the icon or About information | [Icon source](../assets/icon.svg), [icon generator](../assets/make-icon.ps1), `AppInfo`, `AboutWindow.xaml` |
| Change settings or import behavior | `ShortcutItem`, `AppConfig`, `ConfigStore`, `ShortcutFile`, `MainViewModel.Import` and `Export` |
| Change startup or elevation | `StartupRegistration`, `ProtectedFolder`, `App.OnStartup`, `MainWindow.RestartElevated_Click` |
| Coordinate running copies | `SingleInstance` and `SharedHandles` handle the named mutex and events across privilege levels. |

## Window placement

The app uses Per-Monitor V2 awareness. Placement calculations use physical screen pixels and the active monitor's work area. Windows excludes reserved space such as a visible taskbar from that rectangle.

### Worked example

On a 1920 × 1080 display starting at (0, 0), a 40-pixel bottom taskbar leaves a 1920 × 1040 work area.

| Visible size | Alignment | Top-left coordinate |
| --- | --- | --- |
| 800 × 600 | Center, Center | `x = (1920 − 800) / 2 = 560`, `y = (1040 − 600) / 2 = 220` |
| 1600 × 1000 | Center, Bottom | `x = 160`, `y = 1040 − 1000 = 40` |
| 2400 × 1500 | Center, Bottom | `x = 0`, `y = 0` because both dimensions exceed the available space |

Each axis is handled independently. Excess width anchors to the left, excess height to the top. When centering leaves an odd pixel, it falls on the right or bottom.

**Fill a corner** uses half the width and half the height of the work area. An odd pixel goes to the right or bottom window. **Percent of screen** takes whole percentages of the work area and rounds down.

For both, `KeepAligned` moves a window back to its corner or edge when the app chose a different size.

**Physical pixels** passes the saved size through. **Ignore scaling** multiplies each dimension by `monitor DPI / 96` at execution time and rounds to whole pixels. At 144 DPI the second row's 1600 × 1000 preset produces the third row. The saved dimensions stay unchanged.

### Frames and monitors

The requested size describes the visible frame. PaneKeys compares the outer Win32 rectangle with the visible frame and compensates for invisible borders. If the margins are unusable, it falls back to the outer rectangle.

A maximized window can have a restored rectangle on a different display. PaneKeys captures the current monitor before restoring the window. Undo can then maximize it on that same display. A DPI transition can trigger another resize, so Undo checks the result and reapplies the size if necessary.

For windows without per-monitor DPI awareness, a frame straddling two displays can have its corners converted at different scales. `WindowMover` uses the target app's coordinate units for those moves.

### Resize and undo

Grow multiplies dimensions by `1 + step / 100`. Shrink divides by the same factor. The result is rounded to whole pixels. Growth stops when either dimension fills the work area. Shrinking stops when the window covers roughly 10% of the work area.

A gap of up to two pixels counts as touching an edge. If a window fills the space between opposite edges, shrinking favors the edge it grew from. Without that history, it shrinks toward the center.

Undo keeps up to 20 snapshots in memory, including the handle, saved placement and window rectangle. It skips closed windows, avoids duplicate consecutive snapshots and treats a held resize as one operation. Restarting clears the history.

## Configuration file

Open **About → Open log folder** to find the active edition's files. The installed and normal development builds use `%AppData%\PaneKeys`. Portable builds use `data` beside the executable.

Exit from the tray before editing `config.json`. The app saves edits about 200 ms after the last change and drops unknown properties on save. Invalid JSON is renamed to `config.json.broken-yyyyMMdd-HHmmss` and replaced with defaults. A file with unusable shortcuts or a higher `version` is copied to `config.json.backup-yyyyMMdd-HHmmss`, then loaded without the parts this version cannot use. The message under **Details** gives the location. If the file cannot be opened within about a second, or the copy cannot be made, the app shows an error and exits without changing it. `app.log` records startup and failures and clears after it exceeds 512 KB.

### Schema version 3

| Field | Default | Meaning |
| --- | --- | --- |
| `items` | Eight shortcuts on first launch | Each item stores its ID, name, enabled state, hotkey, action and placement options. |
| `resizeStepPercent` | `5` | Shared whole-number step, clamped to 1–25. |
| `repeatWhileHeld` / `holdDelayMs` | `true` / `400` | Repeat Grow or Shrink after 200–1500 ms. |
| `colorStrength` | `60` | Group and card tint strength, 20–100. |
| `groups` | Three groups on first launch | Ordered group preferences keyed by color. |
| `darkMode` / `detailsExpanded` | `false` / `false` | Local theme and panel state. |

<details>
<summary><strong>Example JSON with two of the default shortcuts</strong></summary>

This abbreviated configuration has only Center and Top edge. The virtual-key code for C is 67. Left, Up, Right and Down use 37 to 40. Backspace, equals and minus use 8, 187 and 189.

```json
{
  "version": 3,
  "resizeStepPercent": 5,
  "repeatWhileHeld": true,
  "holdDelayMs": 400,
  "colorStrength": 60,
  "darkMode": false,
  "items": [
    {
      "id": "00000000-0000-0000-0000-000000000001",
      "name": "Center",
      "enabled": true,
      "hotkey": {
        "control": false,
        "alt": true,
        "shift": false,
        "windows": true,
        "virtualKey": 67
      },
      "action": "ResizeAndPlace",
      "width": 70,
      "height": 80,
      "scaling": "PercentOfScreen",
      "horizontal": "Center",
      "vertical": "Center",
      "corner": "TopLeft",
      "color": "#E8F1FB"
    },
    {
      "id": "00000000-0000-0000-0000-000000000002",
      "name": "Top edge",
      "enabled": true,
      "hotkey": {
        "control": true,
        "alt": false,
        "shift": true,
        "windows": true,
        "virtualKey": 38
      },
      "action": "TopEdge",
      "width": 1600,
      "height": 1000,
      "scaling": "Physical",
      "horizontal": "Center",
      "vertical": "Center",
      "corner": "TopLeft",
      "color": "#E6F4EA"
    }
  ],
  "groups": [
    { "color": "#E8F1FB", "name": "Sizes", "collapsed": true },
    { "color": "#E6F4EA", "name": "Edges", "collapsed": true }
  ]
}
```

</details>

### Shortcut fields

- `hotkey` combines `virtualKey` with the `windows`, `alt`, `control` and `shift` flags.
- `action` accepts `Center`, `ResizeAndPlace`, `FillCorner`, `LeftEdge`, `RightEdge`, `TopEdge`, `BottomEdge`, `Grow`, `Shrink` or `Undo`.
- `width` and `height` accept 1–20,000, or 1–100 with `PercentOfScreen`. `scaling` accepts `Physical` (default), `IgnoreScaling` or `PercentOfScreen`.
- `horizontal` uses `Left`, `Center` or `Right`. `vertical` uses `Top`, `Center` or `Bottom`. Center uses the vertical setting and retains unused size fields for a later switch to Resize and place.
- `corner` accepts `TopLeft` (default), `TopRight`, `BottomLeft` or `BottomRight`. Only `FillCorner` uses it.
- `color` is the base tint in `#RRGGBB` form. Plain uses `null`. An invalid color becomes Plain. A valid custom color outside the palette has no matching dropdown entry.

A group entry looks like `{ "color": "#E8F1FB", "name": "Browsers", "collapsed": true }`. A null name uses the color's default name. The first entry for each color wins. Unlisted groups follow in palette order, expanded. Group preferences survive removal of the last matching item.

### Migrations and transfer

[AppConfig](../src/PaneKeys.Core/Models/AppConfig.cs) defines the defaults. [ConfigStore](../src/PaneKeys.Core/Configuration/ConfigStore.cs) adds Undo to pre-v2 files and Grow and Shrink to pre-v3 files. If a new default conflicts with an existing shortcut, the added card starts disabled. Legacy `LeftHalf` and `RightHalf` values map to the corresponding edge actions.

For incompatible changes, increment `AppConfig.CurrentVersion` and add a migration. Check old settings and exported files separately. [ShortcutFile](../src/PaneKeys.Core/Configuration/ShortcutFile.cs) accepts shortcut exports and compatible configuration files. Import backs up the previous shortcuts, if there are any, and keeps machine-specific settings. See [Export and import](app.md#export-and-import).

## Administrator startup

Both options start with `--tray`. The UI reads the current Windows registration. Normal startup uses `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` with the value `PaneKeys` or `PaneKeys Portable`. Launching a moved portable copy repairs its existing path.

Elevated sign-in uses a scheduled task named `PaneKeys` with highest privileges. Changing it can trigger a UAC prompt for a short-lived `--set-startup on` or `--set-startup off` process. Cancelling leaves the preference unchanged.

[ProtectedFolder](../src/PaneKeys.Core/Security/ProtectedFolder.cs) checks that the executable lives in its own protected folder under Program Files and that ordinary users cannot modify the installation. A moved file can retain earlier permissions, so the path alone is insufficient.

If a registered target fails validation, an elevated launch can redirect startup to a protected copy or revert to normal startup. An unelevated launch logs the problem. A valid entry belonging to another copy is left alone.

> [!IMPORTANT]
> The project selects the global .NET installation and disables startup hooks. One gap remains: the .NET profiler environment variables, such as `CORECLR_PROFILER`, can still make any .NET app load other code. A program running as the same user could use them to gain administrator rights through PaneKeys, at sign-in or through **Restart as administrator**. Keep normal startup as the default.

[Back to the top](#panekeys-developer-guide) · [User guide](app.md) · [Changelog](../CHANGELOG.md)
