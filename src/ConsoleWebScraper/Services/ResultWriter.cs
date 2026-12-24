using System.Text;

namespace ConsoleWebScraper.Services;

/// <summary>Writes the text files of a scrape.</summary>
internal static class ResultWriter
{
    public static async Task WriteAsync(
        string folder, IReadOnlyList<Uri> links, IReadOnlyList<string> text, CancellationToken ct)
    {
        await File.WriteAllLinesAsync(Path.Combine(folder, "List.txt"), links.Select(link => link.AbsoluteUri), ct);

        // With a byte order mark, so that every Windows program recognizes UTF-8.
        await File.WriteAllLinesAsync(Path.Combine(folder, "Content.txt"), text, Encoding.UTF8, ct);
    }
}
