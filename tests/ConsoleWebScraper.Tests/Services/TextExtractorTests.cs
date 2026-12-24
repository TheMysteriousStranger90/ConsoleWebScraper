using ConsoleWebScraper.Services;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Tests.Services;

public sealed class TextExtractorTests
{
    [Theory]
    [InlineData("<td>&nbsp;</td>")]
    [InlineData("<td>&nbsp;&nbsp; &#160;\u00A0</td>")]
    [InlineData("<p> \r\n\t </p>")]
    [InlineData("")]
    public void Extract_WithBlankText_ReturnsNothing(string html)
    {
        var text = Extract(html);

        Assert.Empty(text);
    }

    [Fact]
    public void Extract_WithBlankCellBetweenText_KeepsTheText()
    {
        var text = Extract("<table><tr><td>Name</td><td>&nbsp;</td><td>Price</td></tr></table>");

        Assert.Equal(["Name", "Price"], text);
    }

    [Theory]
    [InlineData("&quot;Tom &amp; Jerry&quot;", "\"Tom & Jerry\"")]
    [InlineData("&#1071;&#x42F;", "ЯЯ")]
    [InlineData("&#128512; ok", "😀 ok")]
    [InlineData("&copy; 2026 &mdash; it&#39;s", "© 2026 — it's")]
    [InlineData("AT&T", "AT&T")]
    [InlineData("write &amp;lt;p&amp;gt;", "write &lt;p&gt;")]
    public void Extract_WithEntities_DecodesThemOnce(string html, string expected)
    {
        var text = Extract($"<p>{html}</p>");

        Assert.Equal([expected], text);
    }

    [Theory]
    [InlineData("5")]
    [InlineData("Я")]
    public void Extract_WithSingleCharacter_KeepsIt(string character)
    {
        var text = Extract($"<td>{character}</td>");

        Assert.Equal([character], text);
    }

    [Theory]
    [InlineData("one\r\n   two\t\tthree")]
    [InlineData("one&nbsp;two&nbsp;&nbsp;three")]
    [InlineData("  one two three  ")]
    public void Extract_WithRepeatedWhitespace_CollapsesIt(string html)
    {
        var text = Extract($"<p>{html}</p>");

        Assert.Equal(["one two three"], text);
    }

    [Theory]
    [InlineData("<script>var hidden;</script>")]
    [InlineData("<SCRIPT type=\"module\">var hidden;</SCRIPT>")]
    [InlineData("<style>p { color: red }</style>")]
    [InlineData("<template><p>hidden</p></template>")]
    [InlineData("<!-- hidden -->")]
    [InlineData("<meta name=\"description\" content=\"hidden\">")]
    public void Extract_WithInvisibleMarkup_SkipsIt(string html)
    {
        var text = Extract($"<body><p>before</p>{html}<p>after</p></body>");

        Assert.Equal(["before", "after"], text);
    }

    [Fact]
    public void Extract_WithNestedMarkup_KeepsDocumentOrder()
    {
        var text = Extract("<title>T</title><div>a<b>b<i>c</i></b>d</div><p>e</p>");

        Assert.Equal(["T", "a", "b", "c", "d", "e"], text);
    }

    [Fact]
    public void Extract_LeavesTheDocumentUnchanged()
    {
        var document = Parse("<p>text</p><script>var kept;</script>");
        var before = document.DocumentNode.OuterHtml;

        TextExtractor.Extract(document);

        Assert.Equal(before, document.DocumentNode.OuterHtml);
    }

    private static IReadOnlyList<string> Extract(string html) => TextExtractor.Extract(Parse(html));

    private static HtmlDocument Parse(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return document;
    }
}
