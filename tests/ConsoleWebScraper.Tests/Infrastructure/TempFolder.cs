namespace ConsoleWebScraper.Tests.Infrastructure;

/// <summary>A unique folder that is deleted when the test ends.</summary>
internal sealed class TempFolder : IDisposable
{
    private const int MaxDeleteAttempts = 20;

    public string FullPath { get; } = Directory.CreateTempSubdirectory("ConsoleWebScraper-").FullName;

    public string Combine(string name) => Path.Combine(FullPath, name);

    // Antivirus software can hold a new file or folder for a moment. Deleting then either throws or
    // silently leaves an empty folder behind, so try again until the folder is really gone.
    public void Dispose()
    {
        for (var attempt = 1; Directory.Exists(FullPath) && attempt <= MaxDeleteAttempts; attempt++)
        {
            try
            {
                Directory.Delete(FullPath, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < MaxDeleteAttempts)
            {
                Thread.Sleep(100);
            }
        }
    }
}
