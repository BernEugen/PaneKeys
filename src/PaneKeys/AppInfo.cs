namespace PaneKeys;

internal static class AppInfo
{
    public const string Name = "PaneKeys";

    public const string Tagline = "Control your windows from the keyboard.";

    public const string Copyright = "© 2026 BernEugen";

    public const string RepositoryUrl = "https://github.com/BernEugen/PaneKeys";

    public const string License = "MIT License";

    public static string Version => typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "";
}
