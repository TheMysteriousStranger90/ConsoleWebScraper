using System.Collections.Frozen;
using System.Net;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>Extracts the visible text of a page, one entry per text node, in document order.</summary>
internal static class TextExtractor
{
    private static readonly FrozenSet<string> _invisibleElements =
        FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "script", "style", "template");

    public static IReadOnlyList<string> Extract(HtmlDocument document) =>
    [
        .. VisibleTextNodes(document.DocumentNode)
            .Select(node => Normalize(node.InnerText))
            .Where(text => text.Length > 0)
    ];

    // Uses its own stack instead of recursion: the nesting depth is controlled by the page.
    private static IEnumerable<HtmlTextNode> VisibleTextNodes(HtmlNode root)
    {
        var pending = new Stack<HtmlNode>([root]);
        while (pending.TryPop(out var node))
        {
            if (node is HtmlTextNode textNode)
            {
                yield return textNode;
            }
            else if (!_invisibleElements.Contains(node.Name))
            {
                for (var index = node.ChildNodes.Count - 1; index >= 0; index--)
                {
                    pending.Push(node.ChildNodes[index]);
                }
            }
        }
    }

    // Decode first: a non-breaking space is whitespace only once it is no longer "&nbsp;".
    private static string Normalize(string text) =>
        string.Join(' ', WebUtility.HtmlDecode(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
