using System.Text.Json.Serialization;

namespace ConsoleWebScraper.Services;

/// <summary>The content of result.json. Scripts read it: add properties, but never rename or remove them.</summary>
/// <param name="Url">The address the user asked for.</param>
/// <param name="FinalUrl">The address after redirects.</param>
/// <param name="Title">Title of the page, or null.</param>
/// <param name="Links">Left out when the user did not ask for links.</param>
/// <param name="Images">Left out when the user did not ask for images.</param>
internal sealed record ScrapeReport(
    string Url,
    string FinalUrl,
    string? Title,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ScrapeReport.Link>? Links,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ScrapeReport.Image>? Images)
{
    internal sealed record Link(string Url, string Text);

    /// <param name="Url">Where the image comes from.</param>
    /// <param name="File">Path inside the output folder, or null when the image was not saved.</param>
    /// <param name="Error">Why the image was not saved.</param>
    internal sealed record Image(
        string Url,
        string? File,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error);
}
