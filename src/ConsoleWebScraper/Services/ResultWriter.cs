using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace ConsoleWebScraper.Services;

/// <summary>Writes the result files of a scrape, except the images.</summary>
internal static class ResultWriter
{
    // Keeps letters of all languages and "&" readable. The default escapes them for use inside HTML.
    private static readonly ScrapeReportContext _json = new(new JsonSerializerOptions(ScrapeReportContext.Default.Options)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    });

    public static Task WriteLinksAsync(string folder, IReadOnlyList<PageLink> links, CancellationToken ct) =>
        File.WriteAllLinesAsync(Path.Combine(folder, "List.txt"), links.Select(link => link.Address.AbsoluteUri), ct);

    public static Task WriteTextAsync(
        string folder, IReadOnlyList<TextBlock> text, ContentFormat format, CancellationToken ct) =>
        format == ContentFormat.Markdown
            ? File.WriteAllTextAsync(Path.Combine(folder, "Content.md"), MarkdownFormatter.Format(text), ct)
            // With a byte order mark, so that every Windows program recognizes UTF-8.
            : File.WriteAllLinesAsync(
                Path.Combine(folder, "Content.txt"), text.SelectMany(block => block.Text.Split('\n')), Encoding.UTF8, ct);

    public static Task WriteReportAsync(string folder, ScrapeReport report, CancellationToken ct) =>
        File.WriteAllTextAsync(
            Path.Combine(folder, OutputFolder.ReportFile), JsonSerializer.Serialize(report, _json.ScrapeReport), ct);
}
