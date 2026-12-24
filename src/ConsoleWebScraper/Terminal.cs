namespace ConsoleWebScraper;

internal static class Terminal
{
    /// <summary>False in scripts and CI, where a prompt would wait forever.</summary>
    public static bool IsInteractive =>
        !Console.IsInputRedirected && !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("CI") is null;
}
