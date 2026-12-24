using System.Text;
using System.Text.RegularExpressions;

namespace ConsoleWebScraper.Services;

/// <summary>Writes text blocks as Markdown (CommonMark).</summary>
internal static partial class MarkdownFormatter
{
    public static string Format(IReadOnlyList<TextBlock> blocks)
    {
        var markdown = new StringBuilder();
        TextBlock? previous = null;
        foreach (var block in blocks)
        {
            // Items of a list stay together, everything else is separated by a blank line.
            if (previous is not null && (previous.Marker.Length == 0 || block.Marker.Length == 0))
            {
                markdown.Append('\n');
            }

            AppendLines(markdown, block);
            previous = block;
        }

        return markdown.ToString();
    }

    private static void AppendLines(StringBuilder markdown, TextBlock block)
    {
        var isFirst = true;
        foreach (var line in FormatLines(block))
        {
            if (isFirst)
            {
                markdown.Append(' ', block.Indent).Append(block.Marker);
                isFirst = false;
            }
            else if (line.Length > 0)
            {
                markdown.Append(' ', block.Indent + block.Marker.Length);
            }

            markdown.Append(line).Append('\n');
        }
    }

    private static IEnumerable<string> FormatLines(TextBlock block)
    {
        var lines = block.Text.Split('\n');
        switch (block.Kind)
        {
            case BlockKind.Heading:
                return [$"{new string('#', block.Level)} {EscapeInline(string.Join(' ', lines))}"];
            case BlockKind.Preformatted:
                var fence = FenceFor(block.Text);
                return [fence, .. lines, fence];
            default:
                // A backslash at the end of a line is a line break.
                return lines.Select((line, index) => EscapeLine(line) + (index < lines.Length - 1 ? "\\" : ""));
        }
    }

    // A fence must be longer than any run of backticks in the code.
    private static string FenceFor(string code)
    {
        var longest = Backticks().Matches(code).Select(match => match.Length).DefaultIfEmpty().Max();
        return new string('`', Math.Max(3, longest + 1));
    }

    private static string EscapeLine(string line) =>
        ListNumber().Replace(LineStart().Replace(EscapeInline(line), @"\$0"), @"$1\$2");

    private static string EscapeInline(string text) => Inline().Replace(text, @"\$0");

    [GeneratedRegex("`+")]
    private static partial Regex Backticks();

    // Code, emphasis, links, tags and entities. An underscore inside a word is plain text.
    [GeneratedRegex(@"[\\`*\[\]]|<(?=[A-Za-z/!?])|&(?=#?\w+;)|(?<![\p{L}\p{N}])_|_(?![\p{L}\p{N}])")]
    private static partial Regex Inline();

    // Headings, bullets, quotes, underlines and fences mean something only at the start of a line.
    [GeneratedRegex(@"^(?:#{1,6}(?=\s|$)|[-+](?=\s|$)|>|-{2,}(?=\s*$)|=+(?=\s*$)|~{3,})")]
    private static partial Regex LineStart();

    [GeneratedRegex(@"^(\d{1,9})([.)])(?=\s|$)")]
    private static partial Regex ListNumber();
}
