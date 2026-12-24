using System.Collections.Frozen;
using System.Globalization;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>Extracts the visible text of a page in document order, split into blocks the way a browser shows it.</summary>
internal static class TextExtractor
{
    private const int MaxListNumber = 999_999_999;

    private static readonly FrozenSet<string> _invisibleElements = FrozenSet.Create("script", "style", "template", "desc");

    // Everything else, such as <b>, <a> or <span>, continues the current line.
    private static readonly FrozenSet<string> _blockElements = FrozenSet.Create(
        "address", "article", "aside", "blockquote", "body", "button", "caption", "center", "dd", "details", "dialog",
        "dir", "div", "dl", "dt", "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5",
        "h6", "head", "header", "hgroup", "hr", "html", "legend", "li", "main", "menu", "nav", "ol", "optgroup",
        "option", "p", "pre", "search", "section", "select", "summary", "table", "tbody", "textarea", "tfoot", "thead",
        "title", "tr", "ul");

    public static IReadOnlyList<TextBlock> Extract(HtmlDocument document)
    {
        var builder = new TextBlockBuilder();

        // Uses its own stack instead of recursion: the nesting depth is controlled by the page.
        var pending = new Stack<(HtmlNode Node, bool IsEnd)>([(document.DocumentNode, false)]);
        while (pending.TryPop(out var step))
        {
            var (node, isEnd) = step;
            if (isEnd)
            {
                End(node, builder);
            }
            else if (node is HtmlTextNode textNode)
            {
                builder.Append(textNode.InnerText);
            }
            else if (IsVisible(node))
            {
                Start(node, builder);
                pending.Push((node, true));
                for (var index = node.ChildNodes.Count - 1; index >= 0; index--)
                {
                    pending.Push((node.ChildNodes[index], false));
                }
            }
        }

        return builder.Build();
    }

    // The title of an SVG icon is a tooltip. Only the title of the page is text.
    private static bool IsVisible(HtmlNode node) =>
        !_invisibleElements.Contains(node.Name)
        && (node.Name != "title" || node.ParentNode?.Name is null or "head" or "html" or "#document");

    private static void Start(HtmlNode node, TextBlockBuilder builder)
    {
        if (_blockElements.Contains(node.Name))
        {
            builder.EndBlock();
        }

        switch (node.Name)
        {
            case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                builder.HeadingLevel = node.Name[1] - '0';
                break;
            case "pre":
                builder.IsPreformatted = true;
                break;
            case "ol":
                builder.StartList(ReadStart(node));
                break;
            case "ul" or "menu" or "dir":
                builder.StartList(firstNumber: null);
                break;
            case "li":
                builder.StartListItem();
                break;
            case "td" or "th":
                builder.EndCell();
                break;
            case "br":
                builder.BreakLine();
                break;
            case "a" when node.PreviousSibling?.Name == "a":
                // Menus are often written without spaces between the links: styles add them.
                builder.AppendSpace();
                break;
        }
    }

    private static void End(HtmlNode node, TextBlockBuilder builder)
    {
        if (_blockElements.Contains(node.Name))
        {
            builder.EndBlock();
        }

        switch (node.Name)
        {
            case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                builder.HeadingLevel = 0;
                break;
            case "pre":
                builder.IsPreformatted = false;
                break;
            case "ol" or "ul" or "menu" or "dir":
                builder.EndList();
                break;
            case "li":
                builder.EndListItem();
                break;
        }
    }

    private static int ReadStart(HtmlNode list) =>
        int.TryParse(list.GetAttributeValue("start", null), NumberStyles.None, CultureInfo.InvariantCulture, out var start)
        && start <= MaxListNumber
            ? start
            : 1;
}
