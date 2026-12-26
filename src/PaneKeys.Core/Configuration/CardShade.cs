using System.Globalization;

namespace PaneKeys.Configuration;

/// <summary>
/// The shade a card color is drawn in. <c>config.json</c> keeps the pale base tint, which also identifies
/// the color group. Strength only moves the drawn shade further from white, so changing it never
/// touches the saved cards or groups.
/// </summary>
public static class CardShade
{
    public const int DefaultStrength = 60;

    public const int MinStrength = 20;

    public const int MaxStrength = 100;

    public static int ClampStrength(int strength) => Math.Clamp(strength, MinStrength, MaxStrength);

    /// <summary>An uncolored card in dark mode. The same color as SurfaceBrush in Themes/Dark.xaml.</summary>
    public const string DarkSurface = "#2B2F36";

    /// <summary>
    /// The dark mode shade: from the dark card surface toward a deep, saturated version of the color.
    /// The hue is pushed further from white than in light mode, because dark colors look gray sooner,
    /// and then darkened so that light text stays readable.
    /// </summary>
    public static string ApplyDark(string color, int strength)
    {
        return Join(start =>
        {
            int from = Channel(DarkSurface, start);
            int to = Math.Max(0, 255 - ((255 - Channel(color, start)) * 8)) * 55 / 100;
            return from + ((to - from) * ClampStrength(strength) / MaxStrength);
        });
    }

    /// <summary>Half as bright, for a hand-typed color in dark mode.</summary>
    public static string Darken(string color) => Join(start => Channel(color, start) / 2);

    /// <summary>
    /// The base tint at <see cref="MinStrength"/>, and up to five times as far from white at <see cref="MaxStrength"/>.
    /// Each channel keeps its share of the distance, so the hue stays recognizable.
    /// </summary>
    public static string Apply(string color, int strength) => Join(start =>
        Math.Max(0, 255 - ((255 - Channel(color, start)) * ClampStrength(strength) / MinStrength)));

    private static int Channel(string color, int start) =>
        int.Parse(color.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static string Join(Func<int, int> channelAt) =>
        $"#{channelAt(1):X2}{channelAt(3):X2}{channelAt(5):X2}";
}
