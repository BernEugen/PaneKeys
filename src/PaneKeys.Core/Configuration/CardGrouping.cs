namespace PaneKeys.Configuration;

/// <summary>
/// Pure rules for showing cards in color groups. Colors are already normalized:
/// <c>#RRGGBB</c> in upper case, or null for white.
/// </summary>
public static class CardGrouping
{
    /// <summary>
    /// Splits cards into groups by color. Groups follow <paramref name="paletteOrder"/>; colors outside
    /// the palette come after, in the order they first appear. Inside a group, cards keep their list order.
    /// Colors with no card get no group.
    /// </summary>
    public static IReadOnlyList<(string? Color, IReadOnlyList<int> Indices)> Arrange(
        IReadOnlyList<string?> itemColors,
        IReadOnlyList<string?> paletteOrder)
    {
        var byColor = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var firstSeen = new List<string>();
        for (int index = 0; index < itemColors.Count; index++)
        {
            string key = Key(itemColors[index]);
            if (!byColor.TryGetValue(key, out List<int>? list))
            {
                list = [];
                byColor[key] = list;
                firstSeen.Add(key);
            }

            list.Add(index);
        }

        var order = new List<string>();
        foreach (string? color in paletteOrder)
        {
            string key = Key(color);
            if (byColor.ContainsKey(key) && !order.Contains(key))
            {
                order.Add(key);
            }
        }

        order.AddRange(firstSeen.Where(key => !order.Contains(key)));
        return order
            .Select(key => (FromKey(key), (IReadOnlyList<int>)byColor[key]))
            .ToList();
    }

    /// <summary>
    /// The list index of the nearest card with the same color before (<paramref name="step"/> = −1)
    /// or after (+1) the card at <paramref name="index"/>, or −1 when it is first or last in its group.
    /// </summary>
    public static int Neighbor(IReadOnlyList<string?> itemColors, int index, int step)
    {
        if (index < 0 || index >= itemColors.Count || step is not (-1 or 1))
        {
            return -1;
        }

        string key = Key(itemColors[index]);
        for (int other = index + step; other >= 0 && other < itemColors.Count; other += step)
        {
            if (Key(itemColors[other]) == key)
            {
                return other;
            }
        }

        return -1;
    }

    private static string Key(string? color) => color ?? "";

    private static string? FromKey(string key) => key.Length == 0 ? null : key;
}
