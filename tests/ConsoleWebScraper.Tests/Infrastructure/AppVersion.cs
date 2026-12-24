namespace ConsoleWebScraper.Tests.Infrastructure;

internal static class AppVersion
{
    /// <summary>The version from Directory.Build.props, so that raising it does not break the tests.</summary>
    public static string Current { get; } = typeof(Cli).Assembly.GetName().Version!.ToString(fieldCount: 3);
}
