using System.Collections.Frozen;
using System.Globalization;
using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>Extracts the visible text of a page in document order, split into blocks the way a browser shows it.</summary>
internal static class TextExtractor
{
    private const int MaxListNumber = 999_999_999;

    // Links can be nested in each other, so reading each of them completely could take quadratic time.
    private const int MaxLineLength = 500;
    private const int MaxLineNodes = 1000;

    private static readonly FrozenSet<string> _invisibleElements = FrozenSet.Create("script", "style", "template", "desc");

    // Everything else, such as <b>, <a> or <span>, continues the current line.
    private static readonly FrozenSet<string> _blockElements = FrozenSet.Create(
        "address", "article", "aside", "blockquote", "body", "button", "caption", "center", "dd", "details", "dialog",
        "dir", "div", "dl", "dt", "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5",
        "h6", "head", "header", "hgroup", "hr", "html", "legend", "li", "main", "menu", "nav", "ol", "optgroup",
        "option", "p", "pre", "search", "section", "select", "summary", "table", "tbody", "textarea", "tfoot", "thead",
        "title", "tr", "ul");

    public static IReadOnlyList<TextBlock> Extract(HtmlDocument document) =>
        Extract(document.DocumentNode, maxNodes: int.MaxValue, maxNodeLength: int.MaxValue);

    /// <summary>The title of the page, or null.</summary>
    public static string? ExtractTitle(HtmlDocument document) =>
        HtmlTree.Descendants(document.DocumentNode).FirstOrDefault(node => node.Name == "title" && IsVisible(node)) is { } title
        && ExtractLine(title) is { Length: > 0 } text
            ? text
            : null;

    /// <summary>The text of one element on one line, cut when it is very long.</summary>
    public static string ExtractLine(HtmlNode node)
    {
        // Whitespace is collapsed later, so read more characters than the result may have.
        var blocks = Extract(node, MaxLineNodes, maxNodeLength: MaxLineLength * 10);
        var line = string.Join(' ', blocks.Select(block => block.Text)).Replace('\n', ' ');
        if (line.Length <= MaxLineLength)
        {
            return line;
        }

        // Do not cut a character such as an emoji in half.
        var end = char.IsHighSurrogate(line[MaxLineLength - 2]) ? MaxLineLength - 2 : MaxLineLength - 1;
        return $"{line[..end]}…";
    }

    private static IReadOnlyList<TextBlock> Extract(HtmlNode root, int maxNodes, int maxNodeLength)
    {
        var builder = new TextBlockBuilder();
        var visited = 0;

        // Uses its own stack instead of recursion: the nesting depth is controlled by the page.
        var pending = new Stack<(HtmlNode Node, bool IsEnd)>([(root, false)]);
        while (visited++ < maxNodes && pending.TryPop(out var step))
        {
            var (node, isEnd) = step;
            if (isEnd)
            {
                End(node, builder);
                continue;
            }

            // Push one sibling at a time: with a limit, most of a long list is never visited.
            if (node != root && node.NextSibling is { } next)
            {
                pending.Push((next, false));
            }

            if (node is HtmlTextNode textNode)
            {
                var text = textNode.InnerText;
                builder.Append(text.Length > maxNodeLength ? text[..maxNodeLength] : text);
            }
            else if (IsVisible(node))
            {
                Start(node, builder);
                if (IsCell(node) && node != root)
                {
                    builder.StartCell(isJoined: HasOneParagraph(node, maxNodes, maxNodeLength));
                }

                pending.Push((node, true));
                if (node.FirstChild is { } child)
                {
                    pending.Push((child, false));
                }
            }
        }

        return builder.Build();
    }

    // The title of an SVG icon is a tooltip. Only the title of the page is text.
    private static bool IsVisible(HtmlNode node) =>
        !_invisibleElements.Contains(node.Name)
        && (node.Name != "title" || node.ParentNode?.Name is null or "head" or "html" or "#document");

    private static bool IsCell(HtmlNode node) => node.Name is "td" or "th";

    // Tells a cell of a data table from a cell that holds a part of the page layout.
    // A cell with a table inside is always layout. Stopping there also keeps the time linear for nested tables.
    private static bool HasOneParagraph(HtmlNode cell, int maxNodes, int maxNodeLength) =>
        !HtmlTree.Descendants(cell).Take(maxNodes).Any(node => IsCell(node) || node.Name == "table")
        && Extract(cell, maxNodes, maxNodeLength) is [] or [{ Kind: BlockKind.Paragraph, Marker: "" }];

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
            case "td" or "th":
                builder.EndCell();
                break;
        }
    }

    private static int ReadStart(HtmlNode list) =>
        int.TryParse(list.GetAttributeValue("start", null), NumberStyles.None, CultureInfo.InvariantCulture, out var start)
        && start <= MaxListNumber
            ? start
            : 1;
}
