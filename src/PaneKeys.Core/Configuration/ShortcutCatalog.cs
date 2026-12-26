using PaneKeys.Models;

namespace PaneKeys.Configuration;

public static class ShortcutCatalog
{
    public const int MaxShortcuts = 50;

    public const int MinSize = 1;

    public const int MaxSize = 20000;

    /// <summary>
    /// Keys to offer with Win+Alt on a new card, in this order: first the ones the left hand reaches. Left out are
    /// the keys that Windows and its Game Bar use with Win+Alt (digits, arrows, B, D, G, K, M, R, T, W) and others
    /// that were found taken (F, P, Y).
    /// </summary>
    public static IReadOnlyList<int> SuggestedKeys { get; } =
        [.. "QASZXEVCHJLNOUI".Select(letter => (int)letter), .. Enumerable.Range(0x70, 12)];

    /// <summary>
    /// Problems that can be known without asking Windows to register the hotkey.
    /// Only enabled items are checked. Duplicate shortcuts produce an error on every copy.
    /// </summary>
    public static Dictionary<Guid, string> Validate(IReadOnlyList<ShortcutItem> items)
    {
        var errors = new Dictionary<Guid, string>();
        var enabled = items.Where(item => item.Enabled).ToList();

        foreach (ShortcutItem item in enabled)
        {
            if (!item.Hotkey.IsValid)
            {
                errors[item.Id] = "Use Win, Ctrl, Alt, or Shift together with a key.";
                continue;
            }

            int maxSize = item.Scaling == SizeScaleMode.PercentOfScreen ? 100 : MaxSize;
            if (item.Action == ShortcutActionKind.ResizeAndPlace
                && (item.Width < MinSize || item.Width > maxSize || item.Height < MinSize || item.Height > maxSize))
            {
                errors[item.Id] = $"Width and height must be whole numbers from {MinSize} to {maxSize}.";
            }
        }

        IEnumerable<IGrouping<HotkeyGesture, ShortcutItem>> duplicates = enabled
            .Where(item => item.Hotkey.IsValid && !errors.ContainsKey(item.Id))
            .GroupBy(item => item.Hotkey)
            .Where(group => group.Count() > 1);

        foreach (IGrouping<HotkeyGesture, ShortcutItem> group in duplicates)
        {
            List<ShortcutItem> copy = group.ToList();
            foreach (ShortcutItem item in copy)
            {
                string other = string.Join(", ", copy.Where(candidate => candidate.Id != item.Id).Select(candidate => candidate.Name));
                errors[item.Id] = $"This shortcut is also used by {other}.";
            }
        }

        return errors;
    }
}
