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
    public void Extract_WithTableRow_JoinsTheCellsThatHaveText()
    {
        var text = Extract("<table><tr><td>Name</td><td>&nbsp;</td><td>Price</td></tr></table>");

        Assert.Equal(["Name | Price"], text);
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
    public void Extract_WithInlineMarkup_KeepsTheSentenceTogether()
    {
        var text = Extract("<title>T</title><div>Hello, <b>wor<i>ld</i></b>! See <a href=x>this</a>.</div><p>End</p>");

        Assert.Equal(["T", "Hello, world! See this.", "End"], text);
    }

    [Theory]
    [InlineData("<p>one</p><p>two</p>")]
    [InlineData("<p>one<p>two")]
    [InlineData("one<div>two</div>")]
    [InlineData("<div>one<section>two</section></div>")]
    [InlineData("<ul><li>one</li><li>two</li></ul>")]
    [InlineData("<h2>one</h2>two")]
    [InlineData("<table><tr><td>one</td></tr><tr><td>two</td></tr></table>")]
    [InlineData("<dl><dt>one</dt><dd>two</dd></dl>")]
    [InlineData("<p>one<br>two</p>")]
    [InlineData("<p>one<br/><br/>  two</p>")]
    [InlineData("<button>one</button><button>two</button>")]
    [InlineData("<select><option>one<option>two</select>")]
    [InlineData("<td><p>one</p><p>two</p></td>")]
    public void Extract_WithSeparateBlocks_PutsThemOnSeparateLines(string html)
    {
        var text = Extract(html);

        Assert.Equal(["one", "two"], text.SelectMany(block => block.Split('\n')));
    }

    // Editors often wrap the text of every cell in a paragraph.
    [Theory]
    [InlineData("<tr><th><p>Name</p></th><th><p>Price</p></th></tr>")]
    [InlineData("<tr>\n <td><div><p align=left> Name </p></div></td>\n <td>Price</td>\n</tr>")]
    [InlineData("<tr><td><p></p><p>Name</p></td><td><p>Pri<b>ce</b></p><p>&nbsp;</p></td></tr>")]
    public void Extract_WithParagraphInsideCells_KeepsTheRowOnOneLine(string row)
    {
        var text = Extract($"<table>{row}<tr><td><p>Tea</p></td><td><p>5</p></td></tr></table><p>After</p>");

        Assert.Equal(["Name | Price", "Tea | 5", "After"], text);
    }

    [Fact]
    public void Extract_WithLineBreakInsideACell_KeepsTheRowOnOneLine()
    {
        var text = Extract("<table><tr><td>Tea<br>green</td><td>5</td></tr></table>");

        Assert.Equal(["Tea green | 5"], text);
    }

    // Old pages use tables for the layout, with whole articles in one cell.
    [Fact]
    public void Extract_WithSeveralBlocksInACell_KeepsThemApart()
    {
        var text = Extract("""
            <table><tr>
              <td>Menu</td><td><h1>Title</h1><p>One</p><p>Two</p></td><td>Side</td><td><p>bar</p></td>
            </tr></table>
            """);

        Assert.Equal(["Menu", "Title", "One", "Two", "Side | bar"], text);
    }

    [Fact]
    public void Extract_WithListInACell_KeepsTheMarkers()
    {
        var blocks = TextExtractor.Extract(Parse("<table><tr><td>Tea</td><td><ul><li>green</li></ul></td></tr></table>"));

        Assert.Equal([new(BlockKind.Paragraph, "Tea"), new(BlockKind.Paragraph, "green", Marker: "- ")], blocks);
    }

    [Fact]
    public void Extract_WithNestedTables_JoinsOnlyTheInnerRow()
    {
        var text = Extract(
            "<table><tr><td>a<table><tr><td><p>b</p></td><td><p>c</p></td></tr></table></td><td>d</td></tr></table>");

        Assert.Equal(["a", "b | c", "d"], text);
    }

    // Menus are often written without spaces between the links: styles add them.
    [Fact]
    public void Extract_WithAdjacentLinks_KeepsTheWordsApart()
    {
        var text = Extract("<nav><a href=a>Home</a><a href=b>About us</a></nav>");

        Assert.Equal(["Home About us"], text);
    }

    [Fact]
    public void Extract_WithPreformattedText_KeepsSpacesAndLineBreaks()
    {
        var text = Extract("<pre>\n<code>if (a &lt; b)\n    <b>return</b>;\n</code></pre>");

        Assert.Equal(["if (a < b)\n    return;"], text);
    }

    [Fact]
    public void Extract_WithHeadingsAndLists_DescribesTheStructure()
    {
        var blocks = TextExtractor.Extract(Parse("""
            <h2>Plan</h2>
            <ul><li>first<ol start="3"><li>inner</li><li><p>next</p><p>more</p></li></ol></li><li>second</li></ul>
            <p>after</p>
            """));

        Assert.Equal(
            [
                new(BlockKind.Heading, "Plan", Level: 2),
                new(BlockKind.Paragraph, "first", Marker: "- "),
                new(BlockKind.Paragraph, "inner", Marker: "3. ", Indent: 2),
                new(BlockKind.Paragraph, "next", Marker: "4. ", Indent: 2),
                new(BlockKind.Paragraph, "more", Indent: 5),
                new(BlockKind.Paragraph, "second", Marker: "- "),
                new(BlockKind.Paragraph, "after")
            ],
            blocks);
    }

    [Theory]
    [InlineData("<title> Shop &amp;\n Co </title><h1>x</h1>", "Shop & Co")]
    [InlineData("<html><head><title>One</title><title>Two</title></head></html>", "One")]
    [InlineData("<svg><title>icon</title></svg><p>x</p>", null)]
    [InlineData("<title></title>", null)]
    [InlineData("", null)]
    public void ExtractTitle_WithPage_ReturnsTheTitleOfThePage(string html, string? expected)
    {
        var title = TextExtractor.ExtractTitle(Parse(html));

        Assert.Equal(expected, title);
    }

    [Fact]
    public void Extract_WithNestingAtTheLimit_Works()
    {
        var text = Extract(string.Concat(Enumerable.Repeat("<div>", 990)) + "deep");

        Assert.Equal(["deep"], text);
    }

    [Fact]
    public void Extract_LeavesTheDocumentUnchanged()
    {
        var document = Parse("<p>text</p><script>var kept;</script>");
        var before = document.DocumentNode.OuterHtml;

        TextExtractor.Extract(document);

        Assert.Equal(before, document.DocumentNode.OuterHtml);
    }

    private static string[] Extract(string html) => [.. TextExtractor.Extract(Parse(html)).Select(block => block.Text)];

    private static HtmlDocument Parse(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return document;
    }
}
