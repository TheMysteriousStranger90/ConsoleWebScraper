using ConsoleWebScraper.Services;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Tests.Services;

public sealed class HtmlTreeTests
{
    [Theory]
    [InlineData("")]
    [InlineData("text")]
    [InlineData("<div><p>a<b>b</b></p><!-- c --><ul><li>1<li>2</ul></div><p>end")]
    public void Descendants_WithDocument_ReturnsTheSameNodesAsTheParser(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);

        var nodes = HtmlTree.Descendants(document.DocumentNode);

        Assert.Equal(document.DocumentNode.Descendants(), nodes);
    }

    [Fact]
    public void Descendants_WithInnerNode_DoesNotLeaveIt()
    {
        var document = new HtmlDocument();
        document.LoadHtml("<p>one<b>two</b></p><p>three</p>");

        var nodes = HtmlTree.Descendants(document.DocumentNode.ChildNodes[0]);

        Assert.Equal(["one", "two", "two"], nodes.Select(node => node.InnerText));
    }
}
