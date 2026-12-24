using System.Text;

namespace ConsoleWebScraper.Services;

/// <summary>Writes the text files of a scrape.</summary>
internal static class ResultWriter
{
    public static Task WriteLinksAsync(string folder, IReadOnlyList<Uri> links, CancellationToken ct) =>
        File.WriteAllLinesAsync(Path.Combine(folder, "List.txt"), links.Select(link => link.AbsoluteUri), ct);

    public static Task WriteTextAsync(
        string folder, IReadOnlyList<TextBlock> text, ContentFormat format, CancellationToken ct) =>
        format == ContentFormat.Markdown
            ? File.WriteAllTextAsync(Path.Combine(folder, "Content.md"), MarkdownFormatter.Format(text), ct)
            // With a byte order mark, so that every Windows program recognizes UTF-8.
            : File.WriteAllLinesAsync(
                Path.Combine(folder, "Content.txt"), text.SelectMany(block => block.Text.Split('\n')), Encoding.UTF8, ct);
}
