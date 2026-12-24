using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>Extracts the web links of a page, without repeats, in document order.</summary>
internal static class LinkExtractor
{
    public static IReadOnlyList<Uri> Extract(HtmlDocument document, Uri baseUri) =>
    [
        .. document.DocumentNode.Descendants()
            .Where(node => node.Name is "a" or "area")
            .Select(node => node.GetAttributeValue("href", null))
            .Where(href => href is not null && !href.TrimStart().StartsWith('#'))
            .Select(href => PageAddress.Resolve(baseUri, href))
            .OfType<Uri>()
            // Uri equality ignores the fragment, so compare the full text.
            .DistinctBy(link => link.AbsoluteUri)
    ];
}
