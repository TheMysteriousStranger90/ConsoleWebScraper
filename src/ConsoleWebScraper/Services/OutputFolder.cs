namespace ConsoleWebScraper.Services;

/// <summary>Prepares the folder for the result of one scrape.</summary>
internal sealed class OutputFolder(OutputSettings settings, TimeProvider clock)
{
    public const string LogFile = "scraper.log";
    public const string ReportFile = "result.json";
    public const string ImagesFolder = "Images";

    public static bool IsInUse(string path) => Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any();

    /// <param name="requested">The folder to use, or null for a new one named by the current time.</param>
    /// <returns>The full path of the folder. It has an empty log file.</returns>
    public string Create(string? requested)
    {
        var folder = requested is null ? CreateTimestamped() : Path.GetFullPath(requested);
        Directory.CreateDirectory(folder);
        File.Create(Path.Combine(folder, LogFile)).Dispose();

        // The report is written last and means "finished", so an old one must not stay.
        File.Delete(Path.Combine(folder, ReportFile));
        return folder;
    }

    private string CreateTimestamped()
    {
        var name = Path.Combine(Path.GetFullPath(settings.DefaultRoot), $"{clock.GetLocalNow():yyyyMMddHHmmss}");
        var folder = name;
        for (var number = 2; !TryClaim(folder); number++)
        {
            folder = $"{name}-{number}";
        }

        return folder;
    }

    // Two scrapes can start in the same second. Only one of them can create the log file.
    private static bool TryClaim(string folder)
    {
        if (Directory.Exists(folder))
        {
            return false;
        }

        Directory.CreateDirectory(folder);
        var logPath = Path.Combine(folder, LogFile);
        try
        {
            new FileStream(logPath, FileMode.CreateNew).Dispose();
            return true;
        }
        catch (IOException) when (File.Exists(logPath))
        {
            return false;
        }
    }
}
