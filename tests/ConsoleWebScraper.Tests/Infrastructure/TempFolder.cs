namespace ConsoleWebScraper.Tests.Infrastructure;

/// <summary>A unique folder that is deleted when the test ends.</summary>
internal sealed class TempFolder : IDisposable
{
    public string FullPath { get; } = Directory.CreateTempSubdirectory("ConsoleWebScraper-").FullName;

    public string Combine(string name) => Path.Combine(FullPath, name);

    public void Dispose() => Directory.Delete(FullPath, recursive: true);
}
