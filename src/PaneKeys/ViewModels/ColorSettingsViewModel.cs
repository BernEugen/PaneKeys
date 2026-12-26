using System.Windows.Media;
using PaneKeys.Configuration;
using Brush = System.Windows.Media.Brush;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace PaneKeys.ViewModels;

/// <summary>Dark mode and how strong the card colors look. Shared by every card and group.</summary>
public sealed class ColorSettingsViewModel : ObservableObject
{
    private int _strength;
    private bool _dark;

    public ColorSettingsViewModel(int strength, bool dark)
    {
        _dark = dark;
        _strength = CardShade.ClampStrength(strength);
    }

    public event Action? Changed;

    public int Minimum => CardShade.MinStrength;

    public int Maximum => CardShade.MaxStrength;

    public int Strength
    {
        get => _strength;
        set
        {
            if (Set(ref _strength, CardShade.ClampStrength(value)))
            {
                Changed?.Invoke();
            }
        }
    }

    public bool Dark
    {
        get => _dark;
        set
        {
            if (Set(ref _dark, value))
            {
                Changed?.Invoke();
            }
        }
    }

    public Brush ToBrush(string? color) => ToBrush(color, _strength, _dark);

    /// <summary>
    /// Palette colors follow the strength. A color typed into <c>config.json</c> by hand does not, because
    /// it may already be strong. It is drawn as typed, or half as bright in dark mode so text stays readable.
    /// </summary>
    public static Brush ToBrush(string? color, int strength, bool dark)
    {
        string shade;
        if (color is null)
        {
            shade = dark ? CardShade.DarkSurface : "#FFFFFF";
        }
        else if (OptionLists.CardColors.Any(option => option.Value == color))
        {
            shade = dark ? CardShade.ApplyDark(color, strength) : CardShade.Apply(color, strength);
        }
        else
        {
            shade = dark ? CardShade.Darken(color) : color;
        }

        var brush = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(shade));
        brush.Freeze();
        return brush;
    }
}
