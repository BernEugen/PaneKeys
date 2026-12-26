using System.Globalization;
using PaneKeys.Models;
using PaneKeys.Placement;

namespace PaneKeys.ViewModels;

/// <summary>
/// The Grow and Shrink settings. Every Grow and Shrink card shows this same object, so changing one
/// changes all of them, and one Shrink always undoes one Grow.
/// </summary>
public sealed class ResizeSettingsViewModel : ObservableObject
{
    private int _percent;
    private bool _repeatWhileHeld;
    private int _holdDelayMs;

    public ResizeSettingsViewModel(AppConfig config)
    {
        _percent = PlacementMath.ClampStep(config.ResizeStepPercent);
        _repeatWhileHeld = config.RepeatWhileHeld;
        _holdDelayMs = AppConfig.ClampHoldDelay(config.HoldDelayMs);
    }

    public event Action? Changed;

    public int Minimum => PlacementMath.MinStepPercent;

    public int Maximum => PlacementMath.MaxStepPercent;

    public int Percent
    {
        get => _percent;
        set
        {
            if (Set(ref _percent, PlacementMath.ClampStep(value)))
            {
                Raise(nameof(Label));
                Changed?.Invoke();
            }
        }
    }

    public string Label => $"{_percent}%";

    /// <summary>Whether holding the shortcut keeps growing or shrinking.</summary>
    public bool RepeatWhileHeld
    {
        get => _repeatWhileHeld;
        set
        {
            if (Set(ref _repeatWhileHeld, value))
            {
                Changed?.Invoke();
            }
        }
    }

    public int MinimumHoldDelay => AppConfig.MinHoldDelayMs;

    public int MaximumHoldDelay => AppConfig.MaxHoldDelayMs;

    /// <summary>How long the keys are held before the size starts repeating, in milliseconds.</summary>
    public int HoldDelayMs
    {
        get => _holdDelayMs;
        set
        {
            if (Set(ref _holdDelayMs, AppConfig.ClampHoldDelay(value)))
            {
                Raise(nameof(HoldDelayLabel));
                Changed?.Invoke();
            }
        }
    }

    public string HoldDelayLabel => (_holdDelayMs / 1000.0).ToString("0.0#", CultureInfo.CurrentCulture) + " s";
}
