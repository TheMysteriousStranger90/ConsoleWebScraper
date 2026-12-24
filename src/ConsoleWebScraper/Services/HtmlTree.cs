using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

internal static class HtmlTree
{
    /// <summary>
    /// All nodes inside the root, in document order. HtmlNode.Descendants does the same, but its time grows
    /// with the nesting depth, and the depth is controlled by the page.
    /// </summary>
    public static IEnumerable<HtmlNode> Descendants(HtmlNode root)
    {
        var pending = new Stack<HtmlNode>();
        if (root.FirstChild is { } first)
        {
            pending.Push(first);
        }

        while (pending.TryPop(out var node))
        {
            yield return node;
            if (node.NextSibling is { } next)
            {
                pending.Push(next);
            }

            if (node.FirstChild is { } child)
            {
                pending.Push(child);
            }
        }
    }
}
