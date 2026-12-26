using System.Globalization;
using System.Windows.Data;

namespace PaneKeys.ViewModels;

/// <summary>Turns a card color, the color strength and dark mode into the brush of a palette swatch.</summary>
public sealed class CardColorBrushConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        ColorSettingsViewModel.ToBrush(
            values[0] as string,
            values[1] is int strength ? strength : Configuration.CardShade.DefaultStrength,
            values[2] is true);

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
