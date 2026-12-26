using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using PaneKeys.Models;
using PaneKeys.Placement;

namespace PaneKeys.Configuration;

public sealed record ConfigLoadResult(AppConfig Config, string? Warning);

public sealed class ConfigStore
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ConfigStore(string? path = null)
    {
        Path = path ?? DefaultPath;
    }

    public string Path { get; }

    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PaneKeys",
        "config.json");

    /// <summary>
    /// Reads the settings. Throws <see cref="IOException"/> with a message for the user when the file is there but
    /// cannot be opened or kept safe. Going on with defaults would replace settings that may be fine.
    /// </summary>
    public ConfigLoadResult Load()
    {
        if (!File.Exists(Path))
        {
            AppConfig created = AppConfig.CreateDefault();
            Save(created);
            return new ConfigLoadResult(created, null);
        }

        string json = ReadPatiently();
        try
        {
            AppConfig? config = Parse(RenameOldActions(json), out int unreadable);
            if (config is null)
            {
                return Recover("The configuration file was empty.");
            }

            config.Items ??= [];
            string? warning = KeepWhatSavingWouldLose(config, unreadable);
            Normalize(config);
            if (Migrate(config))
            {
                try
                {
                    Save(config);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // The migrated config still runs. The next edit saves it.
                }
            }

            return new ConfigLoadResult(config, warning);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return Recover("The configuration file is damaged and was set aside.");
        }
    }

    /// <summary>Waits a moment for a backup or sync tool that has the file open.</summary>
    private string ReadPatiently()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(Path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == 10)
                {
                    throw new IOException(
                        $"PaneKeys could not open its settings, so it did not start. Nothing was changed.\n\n{ex.Message}\n\n" +
                        "Close any program that is using the file, then start PaneKeys again.",
                        ex);
                }

                Thread.Sleep(100);
            }
        }
    }

    /// <summary>
    /// One value that cannot be read, such as an action from a newer version, makes the whole file fail.
    /// The shortcuts are then read one by one, so only those with such a value are lost.
    /// </summary>
    private static AppConfig? Parse(string json, out int unreadable)
    {
        unreadable = 0;
        try
        {
            return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
        }
        catch (JsonException)
        {
            JsonNode? root = JsonNode.Parse(json, new JsonNodeOptions { PropertyNameCaseInsensitive = true });
            if ((root as JsonObject)?["items"] is not JsonArray items)
            {
                throw;
            }

            for (int index = items.Count - 1; index >= 0; index--)
            {
                try
                {
                    items[index].Deserialize<ShortcutItem>(JsonOptions);
                }
                catch (JsonException)
                {
                    items.RemoveAt(index);
                    unreadable++;
                }
            }

            return root.Deserialize<AppConfig>(JsonOptions);
        }
    }

    /// <summary>
    /// Takes out entries that cannot be used. When that happens, or when a newer version wrote the file, copies the
    /// file first, because the next save keeps only what this version knows. Returns a message for the user, or null.
    /// </summary>
    private string? KeepWhatSavingWouldLose(AppConfig config, int unreadable)
    {
        bool newer = config.Version > AppConfig.CurrentVersion;
        int left = unreadable + config.Items.RemoveAll(item => !IsUsable(item));
        if (!newer && left == 0)
        {
            return null;
        }

        string copy = Path + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        try
        {
            File.Copy(Path, copy, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw CannotKeep(ex);
        }

        string reason = newer ? "The settings were saved by a newer version of PaneKeys, so some may be missing here. " : "";
        if (left > 0)
        {
            reason += left == 1
                ? "A shortcut that this version cannot use was left out. "
                : $"{left} shortcuts that this version cannot use were left out. ";
        }

        return $"{reason}The original file was copied to {copy}.";
    }

    /// <summary>False for an empty entry, and for a number that stands for no action or option.</summary>
    internal static bool IsUsable(ShortcutItem? item) =>
        item is not null
        && Enum.IsDefined(item.Action)
        && Enum.IsDefined(item.Scaling)
        && Enum.IsDefined(item.Horizontal)
        && Enum.IsDefined(item.Vertical)
        && Enum.IsDefined(item.Corner);

    private static IOException CannotKeep(Exception ex) => new(
        $"PaneKeys could not make a copy of its settings, so it did not start. Nothing was changed.\n\n{ex.Message}", ex);

    public void Save(AppConfig config)
    {
        config.Version = AppConfig.CurrentVersion;
        config.Items ??= [];
        Normalize(config);

        string? directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(config, JsonOptions);
        string temporary = Path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, Path, overwrite: true);
    }

    private ConfigLoadResult Recover(string reason)
    {
        string broken = Path + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        try
        {
            File.Move(Path, broken, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw CannotKeep(ex);
        }

        AppConfig fallback = AppConfig.CreateDefault();
        try
        {
            Save(fallback);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The window can still run with defaults. The next edit will try to save again.
        }

        return new ConfigLoadResult(fallback, $"{reason} Defaults were restored. The previous file is at {broken}.");
    }

    /// <summary>
    /// The left and right actions were called LeftHalf and RightHalf while they also set the width.
    /// An unknown action name would make the whole file unreadable, so the old names are always accepted.
    /// </summary>
    internal static string RenameOldActions(string json)
    {
        if (!json.Contains("LeftHalf") && !json.Contains("RightHalf"))
        {
            return json;
        }

        JsonNode? root = JsonNode.Parse(json, new JsonNodeOptions { PropertyNameCaseInsensitive = true });
        if ((root as JsonObject)?["items"] is not JsonArray items)
        {
            return json;
        }

        foreach (JsonObject item in items.OfType<JsonObject>())
        {
            if (item["action"] is JsonValue value && value.TryGetValue(out string? action))
            {
                item["action"] = action switch
                {
                    "LeftHalf" => nameof(ShortcutActionKind.LeftEdge),
                    "RightHalf" => nameof(ShortcutActionKind.RightEdge),
                    _ => action
                };
            }
        }

        return root.ToJsonString();
    }

    /// <summary>Brings an older file up to <see cref="AppConfig.CurrentVersion"/>. Returns true when something changed.</summary>
    internal static bool Migrate(AppConfig config)
    {
        if (config.Version >= AppConfig.CurrentVersion)
        {
            return false;
        }

        if (config.Version < 2)
        {
            AddMissing(config, AppConfig.CreateUndo());
        }

        if (config.Version < 3)
        {
            AddMissing(config, AppConfig.CreateGrow());
            AddMissing(config, AppConfig.CreateShrink());
        }

        config.Version = AppConfig.CurrentVersion;
        return true;
    }

    private static void AddMissing(AppConfig config, ShortcutItem added)
    {
        if (config.Items.Any(item => item.Action == added.Action))
        {
            return;
        }

        // Do not take a chord the user already uses. The card is still added, turned off, so it can be reassigned.
        if (config.Items.Any(item => item.Hotkey.Equals(added.Hotkey)))
        {
            added.Enabled = false;
        }

        config.Items.Add(added);
    }

    /// <summary>
    /// A card color is <c>#RRGGBB</c>, stored in upper case. Anything else, and white itself,
    /// becomes null, which the window shows as the default white.
    /// </summary>
    public static string? NormalizeColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return null;
        }

        string trimmed = color.Trim();
        if (trimmed.Length != 7 || trimmed[0] != '#' || !trimmed.Skip(1).All(Uri.IsHexDigit))
        {
            return null;
        }

        string upper = trimmed.ToUpperInvariant();
        return upper == "#FFFFFF" ? null : upper;
    }

    internal static void Normalize(AppConfig config)
    {
        config.ResizeStepPercent = PlacementMath.ClampStep(config.ResizeStepPercent);
        config.ColorStrength = CardShade.ClampStrength(config.ColorStrength);
        config.HoldDelayMs = AppConfig.ClampHoldDelay(config.HoldDelayMs);

        var seen = new HashSet<Guid>();
        foreach (ShortcutItem item in config.Items)
        {
            if (item.Id == Guid.Empty || !seen.Add(item.Id))
            {
                item.Id = Guid.NewGuid();
            }

            item.Hotkey ??= new HotkeyGesture();
            if (string.IsNullOrWhiteSpace(item.Name))
            {
                item.Name = "Shortcut";
            }

            item.Color = NormalizeColor(item.Color);
        }

        // One entry per color, first one wins. The list order is the order of the groups in the window.
        var groups = new List<GroupSettings>();
        var colors = new HashSet<string>(StringComparer.Ordinal);
        foreach (GroupSettings? group in config.Groups ?? [])
        {
            if (group is null)
            {
                continue;
            }

            group.Color = NormalizeColor(group.Color);
            group.Name = string.IsNullOrWhiteSpace(group.Name) ? null : group.Name.Trim();
            if (!colors.Add(group.Color ?? ""))
            {
                continue;
            }

            groups.Add(group);
        }

        config.Groups = groups;
    }
}
