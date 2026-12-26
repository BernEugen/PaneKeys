using System.Text.Json;
using System.Text.Json.Nodes;
using PaneKeys.Models;

namespace PaneKeys.Configuration;

/// <summary>
/// The file that Export writes and Import reads: the shortcuts, the groups, and the settings that belong to them.
/// Settings of the window itself, such as dark mode, are left out. The fields are named as in <c>config.json</c>,
/// so a copy of that file can be imported too.
/// </summary>
public static class ShortcutFile
{
    private const long MaxBytes = 4 * 1024 * 1024;

    // Listed one by one, so a new setting in AppConfig is not exported by accident.
    private sealed record Content(
        int Version,
        List<ShortcutItem> Items,
        List<GroupSettings> Groups,
        int ColorStrength,
        int ResizeStepPercent,
        bool RepeatWhileHeld,
        int HoldDelayMs);

    public static void Write(string path, AppConfig config)
    {
        var content = new Content(
            AppConfig.CurrentVersion,
            config.Items,
            config.Groups,
            config.ColorStrength,
            config.ResizeStepPercent,
            config.RepeatWhileHeld,
            config.HoldDelayMs);
        File.WriteAllText(path, JsonSerializer.Serialize(content, ConfigStore.JsonOptions));
    }

    /// <summary>
    /// Reads and checks the whole file before anything is changed.
    /// Throws <see cref="InvalidDataException"/> with a message for the user when it cannot be used.
    /// Import keeps the current dark mode and Details panel, whatever the result says about them.
    /// </summary>
    public static AppConfig Read(string path)
    {
        if (new FileInfo(path).Length > MaxBytes)
        {
            throw NotShortcuts();
        }

        AppConfig config;
        try
        {
            string json = File.ReadAllText(path);
            var root = JsonNode.Parse(json, new JsonNodeOptions { PropertyNameCaseInsensitive = true }) as JsonObject;
            if (root?["version"] is not JsonValue version || !version.TryGetValue(out int number)
                || root["items"] is not JsonArray)
            {
                throw NotShortcuts();
            }

            if (number > AppConfig.CurrentVersion)
            {
                throw new InvalidDataException("This file was made by a newer version of the app. Update the app first.");
            }

            config = JsonSerializer.Deserialize<AppConfig>(ConfigStore.RenameOldActions(json), ConfigStore.JsonOptions)
                ?? throw NotShortcuts();
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            throw NotShortcuts(ex);
        }

        if (config.Items.Count == 0)
        {
            throw new InvalidDataException("There are no shortcuts in this file.");
        }

        if (!config.Items.All(ConfigStore.IsUsable))
        {
            throw NotShortcuts();
        }

        ConfigStore.Normalize(config);
        ConfigStore.Migrate(config);
        if (config.Items.Count > ShortcutCatalog.MaxShortcuts)
        {
            throw new InvalidDataException(
                $"This file has {config.Items.Count} shortcuts. The list holds {ShortcutCatalog.MaxShortcuts}.");
        }

        return config;
    }

    private static InvalidDataException NotShortcuts(Exception? inner = null) =>
        new("This is not a file with exported shortcuts, or it is damaged.", inner);
}
