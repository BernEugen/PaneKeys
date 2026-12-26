using System.Runtime.InteropServices;
using PaneKeys.Models;
using PaneKeys.Placement;

namespace PaneKeys.Native;

public sealed record PlacementResult(bool Success, string Message)
{
    /// <summary>True when Grow or Shrink left the window alone because it is already at the limit.</summary>
    public bool AtLimit { get; init; }

    public static PlacementResult Limit(string message) => new(true, message) { AtLimit = true };

    public static PlacementResult Ok(string message) => new(true, message);

    public static PlacementResult Fail(string message) => new(false, message);
}

public readonly record struct WindowInspection(
    IntPtr Handle,
    RectI WindowRect,
    RectI VisibleRect,
    RectI MonitorRect,
    RectI WorkRect,
    int ScalePercent,
    int Dpi);

/// <summary>
/// Moves a top-level window inside the work area of the monitor it is already on.
/// Physical mode uses the typed size as screen pixels.
/// Ignore scaling multiplies that size by the monitor DPI so the window looks like the typed size.
/// </summary>
public sealed class WindowPlacementService
{
    /// <summary>How many moves Undo can step back through.</summary>
    public const int UndoDepth = 20;

    private readonly List<(IntPtr Handle, NativeMethods.SavedPlacement Placement, RectI Window)> _history = [];

    private IntPtr _lastTarget;

    // The last Grow or Shrink result. A window that filled the work area shows no single stuck edge,
    // so this remembers which edge it grew from, for as long as nothing else has moved it.
    private (IntPtr Handle, RectI Visible, Pivot Pivot) _lastScaled;

    public int UndoCount => _history.Count;

    /// <summary>How much one Grow or Shrink changes the size, in percent.</summary>
    public int ResizeStepPercent { get; set; } = PlacementMath.DefaultStepPercent;

    public PlacementResult ApplyToForeground(ShortcutItem item)
    {
        IntPtr hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            return PlacementResult.Fail("No active window to move.");
        }

        return ApplyToWindow(hwnd, item);
    }

    /// <summary>
    /// Another step of a held Grow or Shrink. It belongs to the same Undo step as the press that started it.
    /// Returns null when a different window has come to the front since, so a hold never spills onto it.
    /// </summary>
    public PlacementResult? RepeatOnForeground(ShortcutItem item)
    {
        IntPtr hwnd = Root(NativeMethods.GetForegroundWindow());
        return hwnd != IntPtr.Zero && hwnd == _lastTarget
            ? ApplyToWindow(hwnd, item, continuing: true)
            : null;
    }

    public PlacementResult ApplyToWindow(IntPtr hwnd, ShortcutItem item, bool continuing = false)
    {
        if (item.Action == ShortcutActionKind.Undo)
        {
            return UndoLastMove();
        }

        hwnd = Root(hwnd);
        _lastTarget = hwnd;
        if (!NativeMethods.IsEligible(hwnd))
        {
            return PlacementResult.Fail("No active window to move.");
        }

        if (NativeMethods.IsHungAppWindow(hwnd))
        {
            return PlacementResult.Fail("The active window is not responding.");
        }

        bool scales = item.Action is ShortcutActionKind.Grow or ShortcutActionKind.Shrink;
        bool wasMaximized = NativeMethods.IsZoomed(hwnd);
        if (wasMaximized && item.Action == ShortcutActionKind.Grow)
        {
            return PlacementResult.Limit($"{WindowName(hwnd)} is maximized, so it cannot grow.");
        }

        // Read before restoring, so Undo can bring back a maximized window as maximized.
        bool saved = NativeMethods.TryGetPlacement(hwnd, out NativeMethods.SavedPlacement before);
        saved &= NativeMethods.TryGetWindowRect(hwnd, out RectI beforeWindow);

        // The normal position of a maximized window can be on another monitor. Remember where it is shown now.
        WindowInspection maximizedOn = default;
        bool knowsMonitor = wasMaximized && TryInspect(hwnd, out maximizedOn);

        RestoreIfNeeded(hwnd);

        // Restore is sometimes still settling on the next call. Retry briefly, and only sleep if the first read is not usable.
        WindowInspection inspection = default;
        bool inspected = false;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (attempt > 0)
            {
                Thread.Sleep(20);
            }

            if (TryInspect(hwnd, out inspection)
                && !NativeMethods.IsIconic(hwnd)
                && !NativeMethods.IsZoomed(hwnd))
            {
                inspected = true;
                break;
            }
        }

        if (!inspected && !TryInspect(hwnd, out inspection))
        {
            return PlacementResult.Fail("Could not read the active window or its monitor.");
        }

        if (knowsMonitor
            && inspection.MonitorRect != maximizedOn.MonitorRect
            && WindowMover.Move(hwnd, CenteredOn(maximizedOn.WorkRect, inspection.WindowRect))
            && TryInspect(hwnd, out WindowInspection back))
        {
            inspection = back;

            // Undo maximizes on the monitor that holds the normal position, so that has to be this one.
            if (saved && NativeMethods.TryGetPlacement(hwnd, out NativeMethods.SavedPlacement here))
            {
                before = here with { ShowCommand = before.ShowCommand };
            }
        }

        if (scales)
        {
            return ScaleWindow(hwnd, item.Action == ShortcutActionKind.Grow, inspection, wasMaximized, saved ? before : null, beforeWindow, continuing);
        }

        bool fillsCorner = item.Action == ShortcutActionKind.FillCorner;
        bool usesPercent = item.Action == ShortcutActionKind.ResizeAndPlace && item.Scaling == SizeScaleMode.PercentOfScreen;
        PlacementRequest request = fillsCorner ? PlacementRequest.ForCorner(item.Corner, inspection.WorkRect)
            : usesPercent ? PlacementRequest.ForPercent(item, inspection.WorkRect)
            : PlacementRequest.ForMonitor(item, inspection.Dpi);
        if (!request.KeepSize && (request.Width < 1 || request.Height < 1))
        {
            return PlacementResult.Fail("Enter a width and a height greater than 0.");
        }

        MovePlan plan = PlacementMath.Plan(
            inspection.WorkRect,
            inspection.WindowRect,
            inspection.VisibleRect,
            request);

        if (!WindowMover.Move(hwnd, new RectI(plan.X, plan.Y, plan.Width, plan.Height), plan.Resize))
        {
            return MoveRefused(Marshal.GetLastWin32Error());
        }

        RectI shown = fillsCorner || usesPercent ? KeepAligned(hwnd, inspection.WorkRect, request) : default;
        TellExplorerMoveEnded(hwnd);

        // The window moved, even if it then fought the plan, so this move can be undone.
        if (saved)
        {
            Remember(hwnd, before, beforeWindow);
        }

        if (fillsCorner)
        {
            return DescribeShare($"in the {CornerName(item.Corner)} corner", WindowName(hwnd), shown, request);
        }

        if (usesPercent)
        {
            string where = $"{HorizontalPhrase(item.Horizontal)} and {VerticalPhrase(item.Vertical)}";
            return DescribeShare(where, WindowName(hwnd), shown, request);
        }

        if (!MatchesPlan(hwnd, plan, request, out string? mismatch))
        {
            return PlacementResult.Fail(mismatch ?? "The window did not stay at the requested position.");
        }

        return PlacementResult.Ok(Describe(item, NativeMethods.GetWindowTitle(hwnd), inspection, request));
    }

    /// <summary>
    /// Apps with a smallest size, and apps that round their size such as terminals, do not become exactly the share
    /// of the screen that was asked for. Moves such a window back to its corner or edge, so it stays on the screen and Grow and Shrink still start there.
    /// Returns the visible rectangle that the window ended up with.
    /// </summary>
    private RectI KeepAligned(IntPtr hwnd, RectI work, PlacementRequest request)
    {
        if (!TryInspect(hwnd, out WindowInspection now))
        {
            return default;
        }

        RectI shown = now.VisibleRect;
        RectI target = PlacementMath.Align(work, shown.Width, shown.Height, request.Horizontal, request.Vertical);
        if (target == shown)
        {
            return shown;
        }

        RectI window = now.WindowRect with
        {
            X = now.WindowRect.X + (target.X - shown.X),
            Y = now.WindowRect.Y + (target.Y - shown.Y)
        };
        return WindowMover.Move(hwnd, window, resize: false) && TryInspect(hwnd, out now) ? now.VisibleRect : shown;
    }

    private static string CornerName(CornerPlacement corner) => corner switch
    {
        CornerPlacement.TopLeft => "top left",
        CornerPlacement.TopRight => "top right",
        CornerPlacement.BottomLeft => "bottom left",
        _ => "bottom right"
    };

    private static PlacementResult DescribeShare(string where, string name, RectI shown, PlacementRequest request)
    {
        // Terminals round down to whole lines of text, which is not worth a message.
        const int rounding = 64;
        bool fits = shown.Width <= request.Width + 1 && shown.Width >= request.Width - rounding
            && shown.Height <= request.Height + 1 && shown.Height >= request.Height - rounding;
        return fits
            ? PlacementResult.Ok($"Placed {name} {where} at {shown.Width}×{shown.Height}.")
            : PlacementResult.Fail(
                $"{name} is {where}, but it is {shown.Width}×{shown.Height} instead of " +
                $"{request.Width}×{request.Height}. The app limits its own size.");
    }

    private PlacementResult ScaleWindow(
        IntPtr hwnd,
        bool grow,
        WindowInspection inspection,
        bool wasMaximized,
        NativeMethods.SavedPlacement? before,
        RectI beforeWindow,
        bool continuing)
    {
        string name = WindowName(hwnd);

        // A maximized window shrinks from the full work area, not from the size it had before it was maximized.
        RectI from = wasMaximized ? inspection.WorkRect : inspection.VisibleRect;
        Pivot grewFrom = !wasMaximized && _lastScaled.Handle == hwnd && _lastScaled.Visible == from
            ? _lastScaled.Pivot
            : Pivot.Center;
        Pivot pivot = PlacementMath.PivotOf(inspection.WorkRect, from, grewFrom);
        RectI target = PlacementMath.Scale(inspection.WorkRect, from, ResizeStepPercent, grow, pivot);
        if (target == from)
        {
            return PlacementResult.Limit(grow
                ? $"{name} already fills the work area in one direction, so it cannot grow and keep its shape."
                : $"{name} is already at the smallest size, {PlacementMath.MinAreaShare:P0} of the work area.");
        }

        if (!FrameMargins.TryCreate(inspection.WindowRect, inspection.VisibleRect, out FrameMargins margins))
        {
            margins = default;
        }

        if (!WindowMover.Move(hwnd, PlacementMath.VisibleToWindow(target, margins)))
        {
            return MoveRefused(Marshal.GetLastWin32Error());
        }

        RectI shown = TryInspect(hwnd, out WindowInspection after) ? after.VisibleRect : target;

        // Apps have their own size limits. If one side is stuck, continuing would distort the shape, so put it back.
        bool stuck = (Math.Abs(target.Width - from.Width) > 1 && shown.Width == from.Width)
            || (Math.Abs(target.Height - from.Height) > 1 && shown.Height == from.Height);
        if (stuck)
        {
            if (wasMaximized && before is { } maximized)
            {
                NativeMethods.TrySetPlacement(hwnd, maximized);
            }
            else
            {
                WindowMover.Move(hwnd, inspection.WindowRect);
            }

            return PlacementResult.Fail($"{name} does not allow a {(grow ? "larger" : "smaller")} size.");
        }

        // Some apps round their size, such as terminals. Close the gap that leaves at a right or bottom edge.
        int gapX = pivot.Horizontal == HorizontalPlacement.Right ? target.Right - shown.Right : 0;
        int gapY = pivot.Vertical == VerticalPlacement.Bottom ? target.Bottom - shown.Bottom : 0;
        if ((gapX != 0 || gapY != 0)
            && WindowMover.Move(hwnd, after.WindowRect with { X = after.WindowRect.X + gapX, Y = after.WindowRect.Y + gapY })
            && TryInspect(hwnd, out after))
        {
            shown = after.VisibleRect;
        }

        TellExplorerMoveEnded(hwnd);
        _lastScaled = (hwnd, shown, pivot);
        if (!continuing && before is { } placement)
        {
            Remember(hwnd, placement, beforeWindow);
        }

        return PlacementResult.Ok(
            $"{(grow ? "Grew" : "Shrank")} {name} from {from.Width}×{from.Height} to {shown.Width}×{shown.Height}.");
    }


    /// <summary>The same size in the middle of a work area, or smaller when it does not fit there.</summary>
    private static RectI CenteredOn(RectI work, RectI window)
    {
        int width = Math.Min(window.Width, work.Width);
        int height = Math.Min(window.Height, work.Height);
        return new RectI(work.X + ((work.Width - width) / 2), work.Y + ((work.Height - height) / 2), width, height);
    }

    private static PlacementResult MoveRefused(int error) => PlacementResult.Fail(error == 5
        ? "That window is running with higher permissions. Start PaneKeys as administrator to move it."
        : "Windows refused to move that window.");

    private static string WindowName(IntPtr hwnd)
    {
        string title = NativeMethods.GetWindowTitle(hwnd);
        return string.IsNullOrWhiteSpace(title) ? "The window" : $"\"{title}\"";
    }

    /// <summary>
    /// Puts back the window that a shortcut moved most recently, as it was just before that move.
    /// Pressing it again steps further back. Windows that have closed since are skipped.
    /// </summary>
    public PlacementResult UndoLastMove()
    {
        while (_history.Count > 0)
        {
            (IntPtr hwnd, NativeMethods.SavedPlacement placement, RectI window) = _history[^1];
            _history.RemoveAt(_history.Count - 1);
            if (!NativeMethods.IsWindow(hwnd))
            {
                continue;
            }

            if (NativeMethods.IsHungAppWindow(hwnd))
            {
                return PlacementResult.Fail("The window to undo is not responding.");
            }

            if (!NativeMethods.TrySetPlacement(hwnd, placement))
            {
                int error = Marshal.GetLastWin32Error();
                return PlacementResult.Fail(error == 5
                    ? "That window is running with higher permissions. Start PaneKeys as administrator to move it."
                    : "Windows refused to move that window back.");
            }

            FinishUndo(hwnd, placement, window);
            TellExplorerMoveEnded(hwnd);

            string title = NativeMethods.GetWindowTitle(hwnd);
            string name = string.IsNullOrWhiteSpace(title) ? "the window" : $"\"{title}\"";
            string state = placement.IsMaximized ? "maximized again" : "back where it was";
            string more = _history.Count == 0 ? "Nothing more to undo." : $"{_history.Count} more to undo.";
            return PlacementResult.Ok($"Put {name} {state}. {more}");
        }

        return PlacementResult.Fail("Nothing to undo. Undo puts back a window that a shortcut moved.");
    }

    /// <summary>
    /// An app that arrives on a monitor with another scale resizes itself, so the size that Undo gave it is wrong:
    /// 900×700 became 1350×1050 when going from 100% to 150%. Once it is there, setting it again stays.
    /// </summary>
    private static void FinishUndo(IntPtr hwnd, NativeMethods.SavedPlacement placement, RectI window)
    {
        if (placement.IsMaximized)
        {
            // Its normal size was scaled too, which would show when it is restored.
            if (NativeMethods.TryGetPlacement(hwnd, out NativeMethods.SavedPlacement now) && now != placement)
            {
                NativeMethods.TrySetPlacement(hwnd, placement);
            }

            return;
        }

        // Windows picks a visible place when the old one is on a monitor that is gone. Leave it there.
        if (WindowMover.IsOnAnyMonitor(window)
            && NativeMethods.TryGetWindowRect(hwnd, out RectI current)
            && current != window)
        {
            WindowMover.Move(hwnd, window);
        }
    }

    /// <summary>
    /// File Explorer opens new windows where the last one was, but saves that position only when a drag ends.
    /// Other apps don't get this message, because no drag happened and they may not expect it.
    /// </summary>
    private static void TellExplorerMoveEnded(IntPtr hwnd)
    {
        if (NativeMethods.GetClassName(hwnd) == "CabinetWClass")
        {
            NativeMethods.PostMessage(hwnd, NativeMethods.WmExitSizeMove, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private void Remember(IntPtr hwnd, NativeMethods.SavedPlacement placement, RectI window)
    {
        // Pressing the same shortcut twice leaves the window where it was. One undo step is enough.
        if (_history.Count > 0 && _history[^1] == (hwnd, placement, window))
        {
            return;
        }

        _history.Add((hwnd, placement, window));
        if (_history.Count > UndoDepth)
        {
            _history.RemoveAt(0);
        }
    }

    public bool TryInspect(IntPtr hwnd, out WindowInspection inspection)
    {
        inspection = default;
        hwnd = Root(hwnd);
        if (hwnd == IntPtr.Zero || !NativeMethods.TryGetWindowRect(hwnd, out RectI window))
        {
            return false;
        }

        if (!NativeMethods.TryGetVisibleRect(hwnd, window, out RectI visible))
        {
            visible = window;
        }

        if (!NativeMethods.TryGetMonitor(hwnd, out RectI monitor, out RectI work, out int scale, out int dpi))
        {
            return false;
        }

        inspection = new WindowInspection(hwnd, window, visible, monitor, work, scale, dpi);
        return true;
    }

    private static bool MatchesPlan(IntPtr hwnd, MovePlan plan, PlacementRequest request, out string? mismatch)
    {
        mismatch = null;
        if (!NativeMethods.TryGetWindowRect(hwnd, out RectI window))
        {
            return true;
        }

        if (Math.Abs(window.X - plan.X) > 8 || Math.Abs(window.Y - plan.Y) > 8)
        {
            mismatch = "The window did not stay where it was placed. It may control its own position.";
            return false;
        }

        if (plan.Resize && (Math.Abs(window.Width - plan.Width) > 16 || Math.Abs(window.Height - plan.Height) > 16))
        {
            NativeMethods.TryGetVisibleRect(hwnd, window, out RectI visible);
            int shownWidth = visible.Width > 0 ? visible.Width : window.Width;
            int shownHeight = visible.Height > 0 ? visible.Height : window.Height;
            mismatch =
                $"The window is {shownWidth}×{shownHeight} instead of {request.Width}×{request.Height}. It may have a fixed size.";
            return false;
        }

        return true;
    }

    private static string Describe(ShortcutItem item, string title, WindowInspection inspection, PlacementRequest request)
    {
        string name = string.IsNullOrWhiteSpace(title) ? "the active window" : $"\"{title}\"";
        string action = request.KeepX || request.KeepY
            ? $"Moved {name} to the {EdgeName(request)} edge, size unchanged"
            : request.KeepSize
            ? CenterPhrase(name, request.Vertical)
            : $"Placed {name} at {SizePhrase(item, request)}, {HorizontalPhrase(request.Horizontal)} and {VerticalPhrase(request.Vertical)}";

        return
            $"{action}. Monitor {inspection.MonitorRect.Width}×{inspection.MonitorRect.Height} at {inspection.ScalePercent}% scaling, " +
            $"work area {inspection.WorkRect.Width}×{inspection.WorkRect.Height}.";
    }

    private static string EdgeName(PlacementRequest request) => request.KeepY
        ? request.Horizontal == HorizontalPlacement.Right ? "right" : "left"
        : request.Vertical == VerticalPlacement.Bottom ? "bottom" : "top";

    private static string CenterPhrase(string name, VerticalPlacement vertical) => vertical switch
    {
        VerticalPlacement.Top => $"Placed {name} at the top of the work area, centered horizontally, size unchanged",
        VerticalPlacement.Bottom => $"Placed {name} at the bottom of the work area, centered horizontally, size unchanged",
        _ => $"Centered {name} in the work area"
    };

    private static string SizePhrase(ShortcutItem item, PlacementRequest request)
    {
        if (item.Scaling == SizeScaleMode.IgnoreScaling
            && (request.Width != item.Width || request.Height != item.Height))
        {
            return $"{request.Width}×{request.Height} ({item.Width}×{item.Height} ignoring scaling)";
        }

        return $"{request.Width}×{request.Height}";
    }

    private static string HorizontalPhrase(HorizontalPlacement placement) => placement switch
    {
        HorizontalPlacement.Left => "aligned to the left",
        HorizontalPlacement.Right => "aligned to the right",
        _ => "centered horizontally"
    };

    private static string VerticalPhrase(VerticalPlacement placement) => placement switch
    {
        VerticalPlacement.Top => "aligned to the top of the work area",
        VerticalPlacement.Bottom => "aligned to the bottom of the work area",
        _ => "centered vertically in the work area"
    };

    private static void RestoreIfNeeded(IntPtr hwnd)
    {
        if (!NativeMethods.IsIconic(hwnd) && !NativeMethods.IsZoomed(hwnd))
        {
            return;
        }

        NativeMethods.ShowWindow(hwnd, NativeMethods.SwRestore);
    }

    private static IntPtr Root(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr root = NativeMethods.GetAncestor(hwnd, NativeMethods.GaRoot);
        return root == IntPtr.Zero ? hwnd : root;
    }
}

