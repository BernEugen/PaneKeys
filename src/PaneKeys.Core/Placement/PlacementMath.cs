using PaneKeys.Models;

namespace PaneKeys.Placement;

/// <summary>A pixel rectangle. X and Y are the top-left corner. Units are physical screen pixels.</summary>
public readonly record struct RectI(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;
}

/// <summary>
/// Invisible border between the Win32 window rectangle and the visible DWM frame.
/// Left/Top are how far the visible origin sits inside the window origin.
/// </summary>
public readonly record struct FrameMargins(int Left, int Top, int Right, int Bottom)
{
    /// <summary>
    /// DWM shadow margins are small. A larger gap means the frame bounds are not usable,
    /// and the caller should treat the window rectangle as the visible rectangle.
    /// </summary>
    public static bool TryCreate(RectI window, RectI visible, out FrameMargins margins)
    {
        int left = visible.X - window.X;
        int top = visible.Y - window.Y;
        int right = window.Right - visible.Right;
        int bottom = window.Bottom - visible.Bottom;
        if (left is < 0 or > 80 || top is < 0 or > 80 || right is < 0 or > 80 || bottom is < 0 or > 80)
        {
            margins = default;
            return false;
        }

        margins = new FrameMargins(left, top, right, bottom);
        return true;
    }
}

public readonly record struct PlacementRequest(
    bool KeepSize,
    int Width,
    int Height,
    HorizontalPlacement Horizontal,
    VerticalPlacement Vertical,
    bool KeepX = false,
    bool KeepY = false)
{
    public static PlacementRequest From(ShortcutItem item)
    {
        if (item.Action == ShortcutActionKind.Center)
        {
            return new PlacementRequest(
                KeepSize: true,
                item.Width,
                item.Height,
                HorizontalPlacement.Center,
                item.Vertical);
        }

        if (item.Action is ShortcutActionKind.LeftEdge or ShortcutActionKind.RightEdge)
        {
            return new PlacementRequest(
                KeepSize: true,
                item.Width,
                item.Height,
                item.Action == ShortcutActionKind.RightEdge ? HorizontalPlacement.Right : HorizontalPlacement.Left,
                VerticalPlacement.Center,
                KeepY: true);
        }

        if (item.Action is ShortcutActionKind.TopEdge or ShortcutActionKind.BottomEdge)
        {
            return new PlacementRequest(
                KeepSize: true,
                item.Width,
                item.Height,
                HorizontalPlacement.Center,
                item.Action == ShortcutActionKind.BottomEdge ? VerticalPlacement.Bottom : VerticalPlacement.Top,
                KeepX: true);
        }

        return new PlacementRequest(
            KeepSize: false,
            item.Width,
            item.Height,
            item.Horizontal,
            item.Vertical);
    }

    /// <summary>
    /// A quarter of the work area, in one of its corners. When a side has an odd number of pixels,
    /// the right or bottom window gets the extra one, so four windows leave no gap.
    /// </summary>
    public static PlacementRequest ForCorner(CornerPlacement corner, RectI work)
    {
        bool right = corner is CornerPlacement.TopRight or CornerPlacement.BottomRight;
        bool bottom = corner is CornerPlacement.BottomLeft or CornerPlacement.BottomRight;
        int left = work.Width / 2;
        int top = work.Height / 2;
        return new PlacementRequest(
            KeepSize: false,
            right ? work.Width - left : left,
            bottom ? work.Height - top : top,
            right ? HorizontalPlacement.Right : HorizontalPlacement.Left,
            bottom ? VerticalPlacement.Bottom : VerticalPlacement.Top);
    }

    /// <summary>A share of the work area, from the percentages typed on the card.</summary>
    public static PlacementRequest ForPercent(ShortcutItem item, RectI work) => new(
        KeepSize: false,
        PlacementMath.PercentOf(work.Width, item.Width),
        PlacementMath.PercentOf(work.Height, item.Height),
        item.Horizontal,
        item.Vertical);

    /// <summary>
    /// Applies the shortcut's scaling using the monitor DPI (96 is 100%).
    /// The returned width and height are physical screen pixels.
    /// </summary>
    public static PlacementRequest ForMonitor(ShortcutItem item, int dpi)
    {
        PlacementRequest request = From(item);
        if (request.KeepSize)
        {
            return request;
        }

        return request with
        {
            Width = PlacementMath.ToPhysicalSize(request.Width, item.Scaling, dpi),
            Height = PlacementMath.ToPhysicalSize(request.Height, item.Scaling, dpi)
        };
    }
}

/// <summary>Where to pass to SetWindowPos. When <see cref="Resize"/> is false, the size fields are the current window size.</summary>
public readonly record struct MovePlan(int X, int Y, int Width, int Height, bool Resize)
{
    public RectI Rect => new(X, Y, Width, Height);
}

/// <summary>The part of a window that stays put when it grows or shrinks.</summary>
public readonly record struct Pivot(HorizontalPlacement Horizontal, VerticalPlacement Vertical)
{
    public static Pivot Center { get; } = new(HorizontalPlacement.Center, VerticalPlacement.Center);
}

/// <summary>
/// Pure placement. Every input and output is in physical pixels of one monitor.
/// The work rectangle must already exclude the taskbar.
/// </summary>
public static class PlacementMath
{
    public const int DefaultStepPercent = 5;

    public const int MinStepPercent = 1;

    public const int MaxStepPercent = 25;

    /// <summary>Shrink stops when the window covers this share of the work area.</summary>
    public const double MinAreaShare = 0.10;

    /// <summary>A window this many pixels from an edge still counts as stuck, because some apps round their size.</summary>
    public const int StuckTolerance = 2;

    public static int ClampStep(int percent) => Math.Clamp(percent, MinStepPercent, MaxStepPercent);

    /// <summary>
    /// The edges a window is stuck to, which stay put when it grows or shrinks.
    /// A window that touches two opposite edges fills that direction and is stuck to neither, so
    /// <paramref name="whenFilled"/> decides: the edge it grew from, or the center when that is not known.
    /// </summary>
    public static Pivot PivotOf(RectI work, RectI visible, Pivot whenFilled)
    {
        bool left = Math.Abs(visible.X - work.X) <= StuckTolerance;
        bool right = Math.Abs(visible.Right - work.Right) <= StuckTolerance;
        bool top = Math.Abs(visible.Y - work.Y) <= StuckTolerance;
        bool bottom = Math.Abs(visible.Bottom - work.Bottom) <= StuckTolerance;
        return new Pivot(
            (left, right) switch
            {
                (true, true) => whenFilled.Horizontal,
                (true, false) => HorizontalPlacement.Left,
                (false, true) => HorizontalPlacement.Right,
                _ => HorizontalPlacement.Center
            },
            (top, bottom) switch
            {
                (true, true) => whenFilled.Vertical,
                (true, false) => VerticalPlacement.Top,
                (false, true) => VerticalPlacement.Bottom,
                _ => VerticalPlacement.Center
            });
    }

    /// <summary>
    /// One Grow or Shrink. Width and height change by the same factor, so the aspect ratio stays.
    /// Grow multiplies by 1 + step and Shrink divides by it, so one undoes the other.
    /// The side or corner given by <paramref name="pivot"/> stays put. A centered pivot keeps the center,
    /// unless that would push an edge out of the work area.
    /// Grow stops when the width or height fills the work area, and leaves a larger window alone.
    /// Shrink stops at <see cref="MinAreaShare"/>.
    /// Returns <paramref name="visible"/> unchanged when the window is already at that limit.
    /// </summary>
    public static RectI Scale(RectI work, RectI visible, int stepPercent, bool grow, Pivot pivot)
    {
        if (visible.Width < 1 || visible.Height < 1 || work.Width < 1 || work.Height < 1)
        {
            return visible;
        }

        double step = 1 + (ClampStep(stepPercent) / 100.0);
        double largest = Math.Min((double)work.Width / visible.Width, (double)work.Height / visible.Height);
        if (grow && largest <= 1)
        {
            // Fitting a window that is larger than the work area would make it smaller.
            return visible;
        }

        double factor = step;
        if (!grow)
        {
            double smallest = Math.Sqrt(
                MinAreaShare * work.Width * work.Height / ((double)visible.Width * visible.Height));
            if (smallest >= 1)
            {
                return visible;
            }

            factor = Math.Max(1 / step, smallest);
        }

        factor = Math.Min(factor, largest);
        int width = Math.Clamp((int)Math.Round(visible.Width * factor), 1, work.Width);
        int height = Math.Clamp((int)Math.Round(visible.Height * factor), 1, work.Height);
        if (width == visible.Width && height == visible.Height)
        {
            return visible;
        }

        int x = pivot.Horizontal switch
        {
            HorizontalPlacement.Left => work.X,
            HorizontalPlacement.Right => work.Right - width,
            _ => visible.X + ((visible.Width - width) / 2)
        };
        int y = pivot.Vertical switch
        {
            VerticalPlacement.Top => work.Y,
            VerticalPlacement.Bottom => work.Bottom - height,
            _ => visible.Y + ((visible.Height - height) / 2)
        };
        return new RectI(
            Math.Clamp(x, work.X, work.Right - width),
            Math.Clamp(y, work.Y, work.Bottom - height),
            width,
            height);
    }

    public static RectI Align(
        RectI work,
        int width,
        int height,
        HorizontalPlacement horizontal,
        VerticalPlacement vertical)
    {
        if (width < 1)
        {
            width = 1;
        }

        if (height < 1)
        {
            height = 1;
        }

        int x = horizontal switch
        {
            HorizontalPlacement.Left => work.X,
            HorizontalPlacement.Right => work.Right - width,
            _ => work.X + ((work.Width - width) / 2)
        };

        int y = vertical switch
        {
            VerticalPlacement.Top => work.Y,
            VerticalPlacement.Bottom => work.Bottom - height,
            _ => work.Y + ((work.Height - height) / 2)
        };

        // A window larger than the work area is pinned so its top-left stays reachable.
        if (width > work.Width)
        {
            x = work.X;
        }

        if (height > work.Height)
        {
            y = work.Y;
        }

        return new RectI(x, y, width, height);
    }

    public static RectI VisibleToWindow(RectI visible, FrameMargins margins)
    {
        return new RectI(
            visible.X - margins.Left,
            visible.Y - margins.Top,
            visible.Width + margins.Left + margins.Right,
            visible.Height + margins.Top + margins.Bottom);
    }

    /// <summary>
    /// Converts a typed size to physical pixels. Ignore scaling multiplies by <paramref name="dpi"/> / 96.
    /// Physical mode returns the typed size. A missing DPI is treated as 96.
    /// </summary>
    public static int ToPhysicalSize(int size, SizeScaleMode mode, int dpi)
    {
        if (size <= 0 || mode != SizeScaleMode.IgnoreScaling)
        {
            return size;
        }

        if (dpi <= 0)
        {
            dpi = 96;
        }

        return (int)((size * (long)dpi + 48L) / 96L);
    }

    /// <summary>At least one pixel for any percentage above zero, so a tiny share is not mistaken for a missing size.</summary>
    public static int PercentOf(int length, int percent) =>
        percent <= 0 ? 0 : Math.Max(1, (int)(length * (long)percent / 100));

    public static MovePlan Plan(RectI work, RectI currentWindow, RectI currentVisible, PlacementRequest request)
    {
        if (request.KeepSize)
        {
            RectI aligned = Align(
                work,
                currentVisible.Width,
                currentVisible.Height,
                request.Horizontal,
                request.Vertical);
            return new MovePlan(
                request.KeepX ? currentWindow.X : currentWindow.X + (aligned.X - currentVisible.X),
                request.KeepY ? currentWindow.Y : currentWindow.Y + (aligned.Y - currentVisible.Y),
                currentWindow.Width,
                currentWindow.Height,
                Resize: false);
        }

        RectI targetVisible = Align(work, request.Width, request.Height, request.Horizontal, request.Vertical);

        if (!FrameMargins.TryCreate(currentWindow, currentVisible, out FrameMargins margins))
        {
            margins = default;
        }

        RectI window = VisibleToWindow(targetVisible, margins);
        return new MovePlan(window.X, window.Y, window.Width, window.Height, Resize: true);
    }
}
