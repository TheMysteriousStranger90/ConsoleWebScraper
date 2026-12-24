using ConsoleWebScraper.Services;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Tests.Services;

public sealed class ImageExtractorTests
{
    private static readonly Uri _base = new("https://example.com/blog/");

    [Theory]
    [InlineData("<img src=\"a.png\">", "https://example.com/blog/a.png")]
    [InlineData("<IMG SRC='//cdn.test/a.png'>", "https://cdn.test/a.png")]
    [InlineData("<img src=\"/a.png?x=1&amp;y=2\">", "https://example.com/a.png?x=1&y=2")]
    [InlineData("<img data-src=\"real.png\">", "https://example.com/blog/real.png")]
    [InlineData("<img src=\"data:image/gif;base64,R0lGOD\" data-src=\"real.png\">", "https://example.com/blog/real.png")]
    [InlineData("<img src=\"\" srcset=\"small.png 480w, large.png 800w\">", "https://example.com/blog/small.png")]
    [InlineData("<img srcset=\"only.png, big.png 2x\">", "https://example.com/blog/only.png")]
    [InlineData("<img src=\"a.png\" data-src=\"b.png\" srcset=\"c.png 2x\">", "https://example.com/blog/a.png")]
    public void Extract_WithImage_ReturnsItsAbsoluteAddress(string html, string expected)
    {
        var images = Extract(html);

        Assert.Equal([expected], images);
    }

    [Theory]
    [InlineData("<img>")]
    [InlineData("<img src=\"\">")]
    [InlineData("<img src=\"data:image/png;base64,iVBORw0KGgo=\">")]
    [InlineData("<img srcset=\"data:image/png;base64,iVBORw0KGgo= 1x\">")]
    [InlineData("<img srcset=\" , \">")]
    [InlineData("<img src=\"blob:https://example.com/1\">")]
    [InlineData("<img src=\"file:///C:/Windows/x.png\">")]
    [InlineData("<script>var s = '<img src=\"a.png\">';</script>")]
    public void Extract_WithoutWebImage_ReturnsNothing(string html)
    {
        var images = Extract(html);

        Assert.Empty(images);
    }

    [Fact]
    public void Extract_WithRepeatedImages_KeepsTheFirstInPageOrder()
    {
        var images = Extract("""<img src="b.png"><img src="a.png"><img src="/blog/b.png"><img src="b.png#x"><img src="b.png?v=2">""");

        Assert.Equal(
            ["https://example.com/blog/b.png", "https://example.com/blog/a.png", "https://example.com/blog/b.png?v=2"],
            images);
    }

    private static string[] Extract(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return [.. ImageExtractor.Extract(document, _base).Select(image => image.AbsoluteUri)];
    }
}
