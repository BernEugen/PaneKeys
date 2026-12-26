# PaneKeys user guide

**User guide** · [Developer guide](development.md) · [Changelog](../CHANGELOG.md)

PaneKeys moves and resizes the window you're working in. Give a favorite size and position a shortcut, then use it in your browser, editor or any other window that lets you resize it.

**Get started** &nbsp; [Install](#install-panekeys) · [Try the shortcuts](#default-shortcuts) · [Create a shortcut](#create-a-shortcut)

**Arrange windows** &nbsp; [Position](#position-a-window) · [Grow and shrink](#grow-and-shrink) · [Undo](#undo-a-move) · [Monitors and scaling](#monitors-and-scaling)

**Manage PaneKeys** &nbsp; [Groups and colors](#groups-and-colors) · [Export and import](#export-and-import) · [Tray and startup](#tray-and-startup) · [Settings and logs](#settings-and-logs) · [Troubleshooting](#troubleshooting)

## Install PaneKeys

On 64-bit Windows 10 or 11, pick a file from the [latest release](https://github.com/BernEugen/PaneKeys/releases/latest). Both include .NET.

| | Installer | Portable ZIP |
| --- | --- | --- |
| **First run** | Run `PaneKeys-Setup-<version>.exe` and approve the installation. | Extract the whole ZIP into a folder you can write to. Open `PaneKeys.exe` there. |
| **Open again** | Search for PaneKeys in the Start menu. | Run `PaneKeys.exe` from the same folder. |
| **Update** | Run the newer installer. It keeps your settings. | Exit PaneKeys from the tray. Replace the program files and keep the `data` folder. |
| **Remove** | Uninstall through Windows. Your settings stay on the PC. | Turn off **Start with Windows**, exit PaneKeys and delete the folder. Save `data` first if you want to keep your settings. |

Only one copy runs at a time. If you open the portable app while the installed one is running, you'll see the installed copy. Check **About** for the word “portable”. To switch copies, right-click the tray icon and choose **Exit** first.

## Default shortcuts

Try this with a browser window. Press <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>C</kbd> to center it and give it a comfortable size. Then press <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>Backspace</kbd> to put it back.

| Press | Result |
| --- | --- |
| <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>C</kbd> | Center the window at 70% of the width and 80% of the height of the available space. |
| <kbd>Win</kbd> + <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>↑</kbd> | Move to the top edge. The size stays the same. |
| <kbd>Win</kbd> + <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>↓</kbd> | Move to the bottom edge. |
| <kbd>Win</kbd> + <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>←</kbd> | Move to the left edge. |
| <kbd>Win</kbd> + <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>→</kbd> | Move to the right edge. |
| <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>=</kbd> | Grow by 5%. Hold to keep growing. |
| <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>-</kbd> | Shrink by one step. Hold to keep shrinking. |
| <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>Backspace</kbd> | Undo the most recent PaneKeys move, even after switching windows. |

To center a window **without resizing it**, change the first card's action to **Center (keep size)**.

They come in three colored groups: **Sizes**, **Edges** and **Grow, shrink, undo**. Click a group to see its shortcuts. [Rename or rearrange them](#groups-and-colors) as you like.

<p align="center">
  <img src="images/main-light.png" width="620" alt="The Sizes and Edges groups are folded. The Grow, shrink, undo group is open and shows the Grow and Shrink cards.">
</p>

These shortcuts work while PaneKeys is open or in the system tray. You can change or remove any of them.

## Create a shortcut

Suppose you want a notes window on the right with room to read on the left.

1. Click **Add shortcut**. PaneKeys scrolls to the new card in the **Plain** group.
2. Name it **Notes, right side**. Click the button beside **Shortcut**, press your preferred combination and release the keys. Try <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>A</kbd> if it's available. Press <kbd>Esc</kbd> to cancel recording.
3. Choose **Resize and place**. Enter **900** for width and **800** for height. Leave **Scaling** on **Physical pixels**.
4. Set **Horizontal** to **Right** and **Vertical** to **Center**.
5. Switch to your notes and press the shortcut. The window should sit halfway down the right edge.

The name helps you remember the shortcut. It works on whichever window is in front, including PaneKeys itself.

Changes save automatically. Use at least one of **Win**, **Ctrl**, **Alt** or **Shift** with another key. If a combination is taken, look below the card for an explanation. Clear the **On** checkbox to keep a shortcut for later, or click **Remove** to delete it. You can keep up to 50 cards.

## Position a window

The **work area** is the part of your screen available to apps. With a taskbar along the bottom, a bottom-aligned window sits just above it. If the taskbar auto-hides, the window may reach the screen edge.

| What you want | Action | What to set |
| --- | --- | --- |
| Center a window without resizing it | **Center (keep size)** | Choose **Center**, **Top** or **Bottom** for the vertical position. |
| Always use the same size and position | **Resize and place** | Set width, height, scaling and both alignments. |
| Use half, a third or another share of the screen | **Resize and place** | Set **Scaling** to **Percent of screen**, then the width, height and both alignments. |
| Arrange four windows in a 2 × 2 grid | **Fill a corner** | Choose the **Corner**. The size is always a quarter of the work area. |
| Slide a window sideways | **Move to left edge** or **Move to right edge** | The height, width and vertical position stay the same. |
| Slide a window up or down | **Move to top edge** or **Move to bottom edge** | The height, width and horizontal position stay the same. |

**Where will it land?** For **Resize and place**, pick a row with **Vertical** and a column with **Horizontal**.

| Vertical ↓ / Horizontal → | Left | Center | Right |
| --- | :---: | :---: | :---: |
| **Top** | ↖ Top left | ↑ Top center | ↗ Top right |
| **Center** | ← Middle left | • Center | → Middle right |
| **Bottom** | ↙ Bottom left | ↓ Bottom center | ↘ Bottom right |

### Halves, thirds and other shares

With **Percent of screen**, width and height are percentages of the work area, from 1 to 100. The same card works on a small laptop screen and a large monitor.

| Result | Width | Height | Horizontal | Vertical |
| --- | ---: | ---: | --- | --- |
| Left half | 50 | 100 | Left | Center |
| Left third | 33 | 100 | Left | Center |
| Middle third | 34 | 100 | Center | Center |
| Right third | 33 | 100 | Right | Center |
| A quarter of the screen, centered | 50 | 50 | Center | Center |

### Four windows in a grid

Add four shortcuts with **Fill a corner** and choose a different **Corner** for each. Then switch to each window and press the shortcut for its place. On a 1920 × 1080 display with a 40-pixel taskbar, each window becomes 960 × 520.

The size comes from the monitor the window is on, so the same shortcuts work on all your monitors. **Grow** and **Shrink** keep the window in its corner.

Some apps can't become that small. PaneKeys still puts them in the corner, where they overlap their neighbors. Hover over **Details** to see their size.

### Other placements

To put a window in a corner **without resizing it**, use two edge shortcuts in a row. For the upper right, use **Move to right edge** followed by **Move to top edge**.

If you use **Center (keep size)** on a maximized window, PaneKeys first restores it and uses its restored size. Undo brings it back maximized.

## Grow and shrink

Start with an 800 × 400 window. One **Grow** at the default step makes it 840 × 420. One **Shrink** brings it back to 800 × 400. Both dimensions change together to keep the window's shape.

- **In open space**, the center stays in place.
- **Against an edge**, the window grows away from that edge. A gap of up to two pixels counts as touching.
- **In a corner**, the corner stays put. For example, a window in the lower right grows up and to the left.

Change these settings on any Grow or Shrink card. They apply to **all** Grow and Shrink shortcuts.

| Setting | Default | Adjustment |
| --- | --- | --- |
| **Step** | 5% | Choose 1–25% per step. |
| **Repeat while held, after** | On, after 0.4 seconds | Choose a delay of 0.2–1.5 seconds or turn repetition off. |

Once repetition begins, the size changes ten times a second. Release any key to stop. Repetition also stops if you switch windows or reach a limit.

<details>
<summary><strong>Why did the window stop changing size?</strong></summary>

Grow stops when either dimension fills the work area. A maximized window can only shrink, starting from the full work area. Shrink stops when the window covers about 10% of the work area. A smaller window can still grow.

Some apps enforce their own limits. If only one dimension can change, PaneKeys restores the previous size to preserve the shape. Hover over **Details** to see what happened.

</details>

## Undo a move

Press <kbd>Win</kbd> + <kbd>Alt</kbd> + <kbd>Backspace</kbd> repeatedly to go back through up to **20 moves**. If you moved a browser and then switched to your editor, Undo still moves the browser back.

A continuous hold counts as one move. Undo skips closed windows and only tracks changes made with PaneKeys shortcuts. It can't reverse a manual drag or redo an undo. Exiting PaneKeys clears the history.

## Monitors and scaling

PaneKeys uses the monitor where you see the window, even when its restored position is on another display. Each **Resize and place** card has its own scaling choice.

- Choose **Physical pixels** for exact pixel dimensions, for example when preparing screenshots.
- Choose **Ignore scaling** to keep the window a similar size relative to text and controls as you move between displays.
- Choose **Percent of screen** for a share of whichever screen the window is on.

For a saved size of **1600 × 1000**, these are the requested screen pixels.

| Windows display scaling | Physical pixels | Ignore scaling |
| ---: | ---: | ---: |
| 100% | 1600 × 1000 | 1600 × 1000 |
| 125% | 1600 × 1000 | 2000 × 1250 |
| 150% | 1600 × 1000 | 2400 × 1500 |
| 200% | 1600 × 1000 | 3200 × 2000 |

**If part of the window disappears**, compare the requested size with the work area. On a 1920 × 1080 display at 150%, a 2400 × 1500 window extends beyond both edges. PaneKeys puts its top-left corner in reach. Choose **Physical pixels** or enter a smaller size to fit the whole window.

## Groups and colors

Give related cards the same color to group them. For example, choose Blue for your browser and notes cards, then click the group name and type **Reading**. Press <kbd>Tab</kbd> or click elsewhere to save. Clear the name to return to **Blue**.

| To do this | Use this control |
| --- | --- |
| Hide cards while keeping shortcuts active | Click the arrow or any empty part of the group header. |
| Reorder a shortcut within its group | Use ▲ or ▼ on the card. |
| Move the whole group | Use ▲ or ▼ in the header. |
| Move a card to another group | Change its color. It appears at the end of the destination group, which opens automatically. |
| Soften or brighten all group colors | Drag **Colors** at the top. The groups stay the same. |
| Switch between light and dark | Select or clear **Dark**. The title bar follows the theme. |

PaneKeys remembers the name and collapsed state of a color group even when you move its last card away.

## Export and import

To copy your setup to another PC, open **Details → Export…**, save the JSON file and transfer it. On the other PC, choose **Details → Import…**, select the file and review the confirmation.

> [!IMPORTANT]
> Import replaces your shortcuts and groups. If you already have shortcuts, PaneKeys saves a backup first. To undo an import, open **About → Open log folder**, find `shortcuts-before-import-<date>-<time>.json` and import that file.

**Included** — shortcuts, group names, colors, order, collapsed groups, color strength and the shared Grow and Shrink settings.

**Kept on each PC** — dark mode, whether Details is open and how PaneKeys starts at sign-in.

If PaneKeys can't read the file, or it has no shortcuts, more than 50 shortcuts or a newer format, your setup stays unchanged. A shortcut without keys is still imported and shows **Not set**.

## Tray and startup

Closing or minimizing PaneKeys hides it in the system tray. Click its icon to reopen it. Right-click and choose **Exit** to quit and release the shortcuts.

Open **Details** and select **Start with Windows (in the tray)** to have shortcuts ready when you sign in. Both startup options are off initially. Installed and portable copies have separate startup settings.

### Running as administrator

If you need to move an app that's running as administrator, choose **Details → Restart as administrator** and approve the Windows prompt. This applies to the current session. A normal launch returns to standard permissions.

For elevated startup at sign-in, the installed copy also offers **As administrator** under **Start with Windows**. It requires a protected installation under Program Files. The portable edition only supports normal startup at sign-in. See [how administrator startup works](development.md#administrator-startup) for the permission checks and known limitation.

## Settings and logs

Click **About → Open log folder** to find `config.json`, `app.log` and any backups.

| Edition | Folder |
| --- | --- |
| Installed | `%AppData%\PaneKeys` |
| Portable | `data` beside `PaneKeys.exe` |

Before editing `config.json` by hand, choose **Exit** from the tray menu and make a backup. Reopen PaneKeys to load your changes. If the file is damaged, PaneKeys renames it to `config.json.broken-<timestamp>` and restores the defaults. If it can't use some of the shortcuts, or a newer version saved the file, it keeps a copy as `config.json.backup-<timestamp>` and uses the rest. If another program has the file locked, PaneKeys tells you and doesn't start, so your settings stay as they are. See the [configuration reference](development.md#configuration-file) for the fields.

## Troubleshooting

First, hover over **Details** to see the result of the last move or the number of active shortcuts. Open **Details** for import, export and settings messages.

| What you see | What to try |
| --- | --- |
| “Windows did not register this shortcut” | Record another combination. Windows keeps <kbd>Win</kbd> + <kbd>Alt</kbd> with a digit for the taskbar and with some letters for the Game Bar. Tools such as PowerToys can also take combinations. |
| “This shortcut is also used by …” | Two enabled cards use the same keys. Change one or turn it off to let the other work. |
| “No active window to move” | Click inside the intended app. The desktop and taskbar can't be moved. |
| “That window is running with higher permissions” | See [Running as administrator](#running-as-administrator). |
| The size differs from your preset | Check [scaling](#monitors-and-scaling). Some dialogs and games also enforce size limits. |
| A shortcut works in some windows only | Check for a fixed size or administrator permissions. Try the same keys in a normal browser window. |
| No shortcuts work | Check that PaneKeys is in the tray and the cards are on. In `app.log`, look for “Registered N of M shortcuts” at the last launch. |
| The portable copy won't start | Extract all files to a writable folder. If another copy is running, exit it from the tray first. |

Still stuck? [Report an issue](https://github.com/BernEugen/PaneKeys/issues) with the app name, Windows version, screen resolutions, scaling percentages and the shortcut you tried.

[Back to the top](#panekeys-user-guide) · [Developer guide](development.md) · [Changelog](../CHANGELOG.md)
