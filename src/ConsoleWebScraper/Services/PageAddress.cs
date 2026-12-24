using System.Net;

namespace ConsoleWebScraper.Services;

/// <summary>Turns an address written in an HTML attribute into an absolute web address.</summary>
internal static class PageAddress
{
    /// <returns>The absolute address, or null when the value is empty, malformed or not http/https.</returns>
    public static Uri? Resolve(Uri baseUri, string? attributeValue)
    {
        // Browsers ignore line breaks and tabs inside an address, and spaces around it.
        var address = WebUtility.HtmlDecode(attributeValue)?
            .Replace("\r", "").Replace("\n", "").Replace("\t", "")
            .Trim();

        return !string.IsNullOrEmpty(address)
            && Uri.TryCreate(baseUri, address, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                ? uri
                : null;
    }
}
