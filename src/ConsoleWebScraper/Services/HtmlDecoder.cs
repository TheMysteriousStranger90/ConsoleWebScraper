using System.Net.Http.Headers;
using System.Text;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>
/// Decodes a page the way browsers do: byte order mark, then the Content-Type header, then the meta tag, then UTF-8.
/// </summary>
internal static class HtmlDecoder
{
    // Browsers look for the meta tag only at the start of the page.
    private const int MetaSearchBytes = 4096;

    private const int Windows1252 = 1252;
    private const int Latin1 = 28591;
    private const int Ascii = 20127;

    // Legacy encodings such as windows-1251 are not available in .NET until registered.
    static HtmlDecoder() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static string Decode(ReadOnlySpan<byte> content, string? headerCharset)
    {
        if (FindByteOrderMark(content) is { } marked)
        {
            return marked.GetString(content[marked.Preamble.Length..]);
        }

        var encoding = FindEncoding(headerCharset) ?? FindMetaEncoding(content) ?? Encoding.UTF8;
        return encoding.GetString(content);
    }

    private static Encoding? FindByteOrderMark(ReadOnlySpan<byte> content)
    {
        foreach (var encoding in new[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            if (content.StartsWith(encoding.Preamble))
            {
                return encoding;
            }
        }

        return null;
    }

    private static Encoding? FindMetaEncoding(ReadOnlySpan<byte> content)
    {
        // Latin-1 maps every byte to a character, so the tag is readable in any ASCII-compatible encoding.
        var start = new HtmlDocument();
        start.LoadHtml(Encoding.Latin1.GetString(content[..Math.Min(content.Length, MetaSearchBytes)]));

        var encoding = start.DocumentNode.Descendants("meta")
            .Select(ReadCharset)
            .Select(FindEncoding)
            .FirstOrDefault(found => found is not null);

        // The tag was readable as single bytes, so a UTF-16 claim is wrong. Browsers use UTF-8 then.
        return encoding is UnicodeEncoding ? Encoding.UTF8 : encoding;
    }

    private static string? ReadCharset(HtmlNode meta)
    {
        if (meta.GetAttributeValue("charset", null) is { } charset)
        {
            return charset;
        }

        return string.Equals(meta.GetAttributeValue("http-equiv", null), "content-type", StringComparison.OrdinalIgnoreCase)
            && MediaTypeHeaderValue.TryParse(meta.GetAttributeValue("content", null), out var contentType)
                ? contentType.CharSet
                : null;
    }

    private static Encoding? FindEncoding(string? charset)
    {
        var name = charset?.Trim(' ', '"', '\'').ToLowerInvariant();
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        // Common names that .NET does not know.
        if (name == "utf8")
        {
            return Encoding.UTF8;
        }

        if (name.StartsWith("cp125", StringComparison.Ordinal))
        {
            name = $"windows-{name[2..]}";
        }

        try
        {
            var encoding = Encoding.GetEncoding(name);

            // Pages that claim Latin-1 or ASCII often contain windows-1252 quotes and dashes.
            return encoding.CodePage is Latin1 or Ascii ? Encoding.GetEncoding(Windows1252) : encoding;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
