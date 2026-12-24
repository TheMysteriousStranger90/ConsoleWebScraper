using System.Text;
using ConsoleWebScraper.Services;

namespace ConsoleWebScraper.Tests.Services;

public sealed class HtmlDecoderTests
{
    private const string Text = "Привіт, Ёж";

    // "Привіт, Ёж" in windows-1251, written as bytes so the test does not depend on the code under test.
    private static readonly byte[] _text1251 = [0xCF, 0xF0, 0xE8, 0xE2, 0xB3, 0xF2, 0x2C, 0x20, 0xA8, 0xE6];

    [Theory]
    [InlineData("windows-1251")]
    [InlineData("\"Windows-1251\"")]
    [InlineData("cp1251")]
    public void Decode_WithHeaderCharset_UsesIt(string charset)
    {
        var html = HtmlDecoder.Decode(_text1251, charset);

        Assert.Equal(Text, html);
    }

    [Theory]
    [InlineData("<meta charset=\"windows-1251\">")]
    [InlineData("<META CHARSET=windows-1251>")]
    [InlineData("<meta http-equiv=\"Content-Type\" content=\"text/html; charset=windows-1251\">")]
    [InlineData("<meta content='text/html;charset=windows-1251' http-equiv=content-type>")]
    [InlineData("<!-- <meta charset=\"utf-8\"> --><meta name=\"a\" content=\"charset=utf-8\"><meta charset=\"windows-1251\">")]
    public void Decode_WithMetaCharset_UsesIt(string meta)
    {
        var html = HtmlDecoder.Decode([.. Encoding.ASCII.GetBytes(meta), .. _text1251], headerCharset: null);

        Assert.Equal(meta + Text, html);
    }

    [Fact]
    public void Decode_WithHeaderAndMeta_PrefersTheHeader()
    {
        const string html = "<meta charset=\"windows-1251\">" + Text;

        var decoded = HtmlDecoder.Decode(Encoding.UTF8.GetBytes(html), "utf-8");

        Assert.Equal(html, decoded);
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void Decode_WithByteOrderMark_PrefersItToTheHeaderAndDropsIt(string name)
    {
        var encoding = Encoding.GetEncoding(name);
        byte[] content = [.. encoding.GetPreamble(), .. encoding.GetBytes(Text)];

        var html = HtmlDecoder.Decode(content, "windows-1251");

        Assert.Equal(Text, html);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no-such-charset")]
    [InlineData("utf-7")]
    [InlineData("utf8")]
    public void Decode_WithoutUsableCharset_UsesUtf8(string? charset)
    {
        var html = HtmlDecoder.Decode(Encoding.UTF8.GetBytes(Text), charset);

        Assert.Equal(Text, html);
    }

    [Fact]
    public void Decode_WithUnknownHeaderCharset_FallsBackToMeta()
    {
        const string meta = "<meta charset=\"windows-1251\">";

        var html = HtmlDecoder.Decode([.. Encoding.ASCII.GetBytes(meta), .. _text1251], "no-such-charset");

        Assert.Equal(meta + Text, html);
    }

    // The page was readable as ASCII up to the tag, so it cannot be UTF-16.
    [Fact]
    public void Decode_WithUtf16InMeta_UsesUtf8()
    {
        const string html = "<meta charset=\"utf-16\">" + Text;

        var decoded = HtmlDecoder.Decode(Encoding.UTF8.GetBytes(html), headerCharset: null);

        Assert.Equal(html, decoded);
    }

    // Browsers read Latin-1 as windows-1252: pages that claim it often contain these characters.
    [Theory]
    [InlineData("iso-8859-1")]
    [InlineData("us-ascii")]
    [InlineData("latin1")]
    public void Decode_WithLatin1_ReadsWindows1252Punctuation(string charset)
    {
        var html = HtmlDecoder.Decode([0x93, 0xE9, 0x94, 0x80], charset);

        Assert.Equal("“é”€", html);
    }

    [Fact]
    public void Decode_WithEmptyContent_ReturnsAnEmptyString()
    {
        var html = HtmlDecoder.Decode([], headerCharset: null);

        Assert.Empty(html);
    }
}
