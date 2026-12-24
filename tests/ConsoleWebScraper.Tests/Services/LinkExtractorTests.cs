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

    [Theory]
    [InlineData("<a href=/a>Plain</a>", "Plain")]
    [InlineData("<a href=/a> Tom &amp;\n <b>Jer</b>ry </a>", "Tom & Jerry")]
    [InlineData("<a href=/a><h3>Title</h3><p>More</p></a>", "Title More")]
    [InlineData("<a href=/a><img src=x.png alt=pic></a>", "")]
    [InlineData("<a href=/a><style>.x{}</style><svg><title>icon</title></svg>Go</a>", "Go")]
    [InlineData("<a href=/a><img src=x.png></a><a href=/a>Second</a><a href=/a>Third</a>", "Second")]
    [InlineData("<map><area href=/a alt=\"North &amp; South\"></map>", "North & South")]
    public void Extract_WithLink_ReadsItsText(string html, string expected)
    {
        var link = Assert.Single(ExtractLinks(html));

        Assert.Equal(expected, link.Text);
    }

    [Fact]
    public void Extract_WhenReadingStopsInsideATableCell_KeepsTheTextReadSoFar()
    {
        var cell = string.Concat(Enumerable.Repeat("<i>a</i>", 2000));

        var link = Assert.Single(ExtractLinks($"<a href=/a><table><tr><td>{cell}</td></tr></table></a>"));

        Assert.StartsWith("aaa", link.Text);
    }

    [Fact]
    public void Extract_WithVeryLongText_CutsItWithoutBreakingACharacter()
    {
        var link = Assert.Single(ExtractLinks($"<a href=/a>x{string.Concat(Enumerable.Repeat("😀", 1000))}</a>"));

        Assert.InRange(link.Text.Length, 498, 500);
        Assert.EndsWith("😀…", link.Text);
    }

    // Memory shows the amount of work better than time: it does not depend on how busy the computer is.
    [Fact]
    public void Extract_WithNestedLinksAroundManyNodes_ReadsOnlyTheStartForEachLink()
    {
        var document = new HtmlDocument();
        document.LoadHtml(
            string.Concat(Enumerable.Range(0, 100).Select(number => $"<div><a href=/{number}>"))
            + string.Concat(Enumerable.Repeat("word<br>", 20_000)));

        var before = GC.GetAllocatedBytesForCurrentThread();
        var links = LinkExtractor.Extract(document, _page);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(100, links.Count);
        Assert.InRange(allocated, 0, 40_000_000);
    }

    private static string[] Extract(string html) => [.. ExtractLinks(html).Select(link => link.Address.AbsoluteUri)];

    private static IReadOnlyList<PageLink> ExtractLinks(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return LinkExtractor.Extract(document, DocumentBase.Resolve(document, _page));
    }
}
