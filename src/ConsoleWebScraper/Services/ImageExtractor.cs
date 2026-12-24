using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>Extracts the image addresses of a page, without repeats, in document order.</summary>
internal static class ImageExtractor
{
    public static IReadOnlyList<Uri> Extract(HtmlDocument document, Uri baseUri) =>
    [
        .. HtmlTree.Descendants(document.DocumentNode)
            .Where(node => node.Name == "img")
            .Select(node => FindAddress(node, baseUri))
            .OfType<Uri>()
            // The fragment is not sent to the server, so it does not make another image.
            .DistinctBy(image => image.GetLeftPart(UriPartial.Query))
    ];

    // Lazy-loading pages keep a placeholder in src and the real address in data-src or srcset.
    private static Uri? FindAddress(HtmlNode image, Uri baseUri) =>
        PageAddress.Resolve(baseUri, image.GetAttributeValue("src", null))
        ?? PageAddress.Resolve(baseUri, image.GetAttributeValue("data-src", null))
        ?? PageAddress.Resolve(baseUri, FirstCandidate(image.GetAttributeValue("srcset", null)));

    // srcset looks like "small.png 480w, large.png 800w".
    private static string? FirstCandidate(string? sourceSet) =>
        sourceSet?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim(',');
}
