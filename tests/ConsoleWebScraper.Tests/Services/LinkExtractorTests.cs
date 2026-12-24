using ConsoleWebScraper.Services;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Tests.Services;

public sealed class LinkExtractorTests
{
    private static readonly Uri _page = new("https://example.com/docs/guide/page.html?x=1");

    [Theory]
    [InlineData("https://other.test/a", "https://other.test/a")]
    [InlineData("HTTP://Other.test/A", "http://other.test/A")]
    [InlineData("/a", "https://example.com/a")]
    [InlineData("next.html", "https://example.com/docs/guide/next.html")]
    [InlineData("../b", "https://example.com/docs/b")]
    [InlineData("../../../../b", "https://example.com/b")]
    [InlineData("//cdn.test/c", "https://cdn.test/c")]
    [InlineData("?page=2", "https://example.com/docs/guide/page.html?page=2")]
    [InlineData("/s?a=1&amp;b=2", "https://example.com/s?a=1&b=2")]
    [InlineData("other.html#part", "https://example.com/docs/guide/other.html#part")]
    [InlineData("  /padded\n ", "https://example.com/padded")]
    [InlineData("/bro\n\tken", "https://example.com/broken")]
    [InlineData("/ключ", "https://example.com/%D0%BA%D0%BB%D1%8E%D1%87")]
    public void Extract_WithWebLink_ReturnsTheAbsoluteAddress(string href, string expected)
    {
        var links = Extract($"""<a href="{href}">link</a>""");

        Assert.Equal([expected], links);
    }

    [Theory]
    [InlineData("#top")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("javascript:void(0)")]
    [InlineData("JavaScript:alert('https://x.test')")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("tel:+380000000000")]
    [InlineData("data:text/html,hello")]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("http://")]
    [InlineData("https://exa mple.com:port/")]
    public void Extract_WithoutWebAddress_SkipsTheLink(string href)
    {
        var links = Extract($"""<a href="{href}">link</a>""");

        Assert.Empty(links);
    }

    [Theory]
    [InlineData("<a href='/a'>single quotes</a>")]
    [InlineData("<a href=/a>no quotes</a>")]
    [InlineData("<A HREF=\"/a\">upper case</A>")]
    [InlineData("<a class=\"x\"\n  href = \"/a\" target=_blank>spaces</a>")]
    [InlineData("<map><area href=\"/a\"></map>")]
    public void Extract_WithAnyMarkupStyle_FindsTheLink(string html)
    {
        var links = Extract(html);

        Assert.Equal(["https://example.com/a"], links);
    }

    [Theory]
    [InlineData("<link rel=\"stylesheet\" href=\"https://cdn.test/style.css\">")]
    [InlineData("<a data-href=\"https://x.test/\">no href</a>")]
    [InlineData("<script>var s = '<a href=\"https://x.test/\">';</script>")]
    [InlineData("<!-- <a href=\"https://x.test/\">old</a> -->")]
    [InlineData("<p>href=\"https://x.test/\"</p>")]
    public void Extract_WithHrefOutsideALink_IgnoresIt(string html)
    {
        var links = Extract(html);

        Assert.Empty(links);
    }

    [Fact]
    public void Extract_WithRepeatedLinks_KeepsTheFirstInPageOrder()
    {
        var links = Extract("""
            <a href="/b">1</a><a href="/a">2</a><a href="https://example.com/b">3</a><a href="/a#x">4</a>
            """);

        Assert.Equal(["https://example.com/b", "https://example.com/a", "https://example.com/a#x"], links);
    }

    [Fact]
    public void Extract_WithBaseElement_ResolvesAgainstIt()
    {
        var links = Extract("""<base href="/v2/"><a href="intro.html">intro</a>""");

        Assert.Equal(["https://example.com/v2/intro.html"], links);
    }

    private static string[] Extract(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return [.. LinkExtractor.Extract(document, DocumentBase.Resolve(document, _page)).Select(link => link.AbsoluteUri)];
    }
}
