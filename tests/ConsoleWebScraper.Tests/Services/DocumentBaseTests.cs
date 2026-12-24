using ConsoleWebScraper.Services;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Tests.Services;

public sealed class DocumentBaseTests
{
    private static readonly Uri _page = new("https://example.com/docs/page.html");

    [Theory]
    [InlineData("https://cdn.test/root/", "https://cdn.test/root/")]
    [InlineData("/v2/", "https://example.com/v2/")]
    [InlineData("assets/", "https://example.com/docs/assets/")]
    [InlineData("/s?a=1&amp;b=2", "https://example.com/s?a=1&b=2")]
    public void Resolve_WithBaseHref_ReturnsItsAbsoluteAddress(string href, string expected)
    {
        var baseUri = Resolve($"""<head><base href="{href}"></head>""");

        Assert.Equal(expected, baseUri.AbsoluteUri);
    }

    [Theory]
    [InlineData("<p>no base</p>")]
    [InlineData("<base target=\"_blank\">")]
    [InlineData("<base href=\"\">")]
    [InlineData("<base href=\"javascript:void(0)\">")]
    [InlineData("<base href=\"file:///C:/\">")]
    public void Resolve_WithoutUsableBase_ReturnsThePageAddress(string html)
    {
        var baseUri = Resolve(html);

        Assert.Equal(_page, baseUri);
    }

    [Fact]
    public void Resolve_WithSeveralBases_UsesTheFirstWithHref()
    {
        var baseUri = Resolve("""<base target="_top"><base href="/one/"><base href="/two/">""");

        Assert.Equal("https://example.com/one/", baseUri.AbsoluteUri);
    }

    private static Uri Resolve(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return DocumentBase.Resolve(document, _page);
    }
}
