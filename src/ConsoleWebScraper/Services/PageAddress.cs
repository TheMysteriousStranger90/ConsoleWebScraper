using System.Net;

namespace ConsoleWebScraper.Services;

/// <summary>Turns text into an absolute http or https address.</summary>
internal static class PageAddress
{
    /// <summary>Reads an address typed by the user.</summary>
    /// <returns>Null when the text is not an absolute http/https address.</returns>
    public static Uri? Parse(string? text) =>
        Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var uri) && IsWebAddress(uri) ? uri : null;

    /// <summary>Reads an address from an HTML attribute.</summary>
    /// <returns>The absolute address, or null when the value is empty, malformed or not http/https.</returns>
    public static Uri? Resolve(Uri baseUri, string? attributeValue)
    {
        // Browsers ignore line breaks and tabs inside an address, and spaces around it.
        var address = WebUtility.HtmlDecode(attributeValue)?
            .Replace("\r", "").Replace("\n", "").Replace("\t", "")
            .Trim();

        return !string.IsNullOrEmpty(address)
            && Uri.TryCreate(baseUri, address, out var uri)
            && IsWebAddress(uri)
                ? uri
                : null;
    }

    private static bool IsWebAddress(Uri uri) => uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
}
