namespace ConsoleWebScraper.Services;

/// <param name="DefaultRoot">Holds one folder per scrape when the user does not choose a folder.</param>
internal sealed record OutputSettings(string DefaultRoot)
{
    // The spelling "WebScrapperProject" is documented and known to users.
    private const string RootName = "WebScrapperProject";

    public static OutputSettings Default()
    {
        // Empty on systems without a desktop, such as servers and containers.
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        return new OutputSettings(Path.Combine(desktop.Length > 0 ? desktop : Environment.CurrentDirectory, RootName));
    }
}
