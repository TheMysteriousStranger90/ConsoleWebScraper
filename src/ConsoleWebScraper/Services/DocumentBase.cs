using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>Finds the address that the relative links of a page are resolved against.</summary>
internal static class DocumentBase
{
    public static Uri Resolve(HtmlDocument document, Uri pageUri)
    {
        var href = HtmlTree.Descendants(document.DocumentNode)
            .Where(node => node.Name == "base")
            .Select(node => node.GetAttributeValue("href", null))
            .FirstOrDefault(value => value is not null);

        return PageAddress.Resolve(pageUri, href) ?? pageUri;
    }
}
