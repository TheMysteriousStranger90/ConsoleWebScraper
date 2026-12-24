using System.Net;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>Extracts the web links of a page, without repeats, in document order.</summary>
internal static class LinkExtractor
{
    public static IReadOnlyList<PageLink> Extract(HtmlDocument document, Uri baseUri)
    {
        var links = new List<PageLink>();

        // Uri equality ignores the fragment, so compare the full text.
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var node in HtmlTree.Descendants(document.DocumentNode).Where(node => node.Name is "a" or "area"))
        {
            var href = node.GetAttributeValue("href", null);
            if (href is null || href.TrimStart().StartsWith('#') || PageAddress.Resolve(baseUri, href) is not { } address)
            {
                continue;
            }

            if (positions.TryAdd(address.AbsoluteUri, links.Count))
            {
                links.Add(new PageLink(address, ReadText(node)));
            }
            else if (links[positions[address.AbsoluteUri]] is { Text: "" } link)
            {
                // Often a picture and a title link to the same page, and only the second has text.
                links[positions[address.AbsoluteUri]] = link with { Text = ReadText(node) };
            }
        }

        return links;
    }

    private static string ReadText(HtmlNode link) =>
        link.Name == "area"
            ? WebUtility.HtmlDecode(link.GetAttributeValue("alt", "")).Trim()
            : TextExtractor.ExtractLine(link);
}
