using ConsoleWebScraper.Services;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Tests.Services;

public sealed class MarkdownFormatterTests
{
    [Fact]
    public void Format_WithHeadingsAndParagraphs_SeparatesThemWithBlankLines()
    {
        var markdown = Format("<h1>Title</h1><p>One <b>two</b>.</p><h3>Part</h3><p>Three</p>");

        Assert.Equal("# Title\n\nOne two.\n\n### Part\n\nThree\n", markdown);
    }

    [Fact]
    public void Format_WithNestedLists_IndentsThem()
    {
        var markdown = Format("""
            <p>Before</p><ol><li>one<ul><li>a</li><li>b</li></ul></li><li><p>two</p><p>more</p></li></ol><p>After</p>
            """);

        Assert.Equal("Before\n\n1. one\n   - a\n   - b\n2. two\n\n   more\n\nAfter\n", markdown);
    }

    [Fact]
    public void Format_WithPreformattedText_WritesACodeBlock()
    {
        var markdown = Format("<ul><li><pre>a *b*\n  c</pre></li></ul>");

        Assert.Equal("- ```\n  a *b*\n    c\n  ```\n", markdown);
    }

    [Fact]
    public void Format_WithFenceInsideCode_UsesALongerFence()
    {
        var markdown = Format("<pre>```\nx\n```</pre>");

        Assert.Equal("````\n```\nx\n```\n````\n", markdown);
    }

    [Fact]
    public void Format_WithLineBreak_KeepsIt()
    {
        var markdown = Format("<p>one<br>two</p><h2>a<br>b</h2>");

        Assert.Equal("one\\\ntwo\n\n## a b\n", markdown);
    }

    // Plain text of the page must not turn into markup.
    [Theory]
    [InlineData("# not a heading", "\\# not a heading")]
    [InlineData("- not a list", "\\- not a list")]
    [InlineData("+ not a list", "\\+ not a list")]
    [InlineData("2026. Not a list", "2026\\. Not a list")]
    [InlineData("&gt; not a quote", "\\> not a quote")]
    [InlineData("2 * 3 * 4", "2 \\* 3 \\* 4")]
    [InlineData("_private snake_case", "\\_private snake_case")]
    [InlineData("[1] `code`", "\\[1\\] \\`code\\`")]
    [InlineData("&lt;b&gt; and C:\\dir", "\\<b> and C:\\\\dir")]
    [InlineData("write &amp;copy; here", "write \\&copy; here")]
    [InlineData("AT&T, 3.5 - 4 #tag", "AT&T, 3.5 - 4 #tag")]
    [InlineData("---", "\\---")]
    [InlineData("===", "\\===")]
    public void Format_WithSpecialCharacters_EscapesThem(string html, string expected)
    {
        var markdown = Format($"<p>{html}</p>");

        Assert.Equal(expected + "\n", markdown);
    }

    [Fact]
    public void Format_WithoutText_ReturnsAnEmptyString()
    {
        var markdown = Format("<p>&nbsp;</p>");

        Assert.Empty(markdown);
    }

    private static string Format(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return MarkdownFormatter.Format(TextExtractor.Extract(document));
    }
}
