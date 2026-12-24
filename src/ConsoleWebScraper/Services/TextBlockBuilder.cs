using System.Net;
using System.Text;

namespace ConsoleWebScraper.Services;

/// <summary>Collects the text of a page into blocks and collapses whitespace like a browser does.</summary>
internal sealed class TextBlockBuilder
{
    private readonly List<TextBlock> _blocks = [];
    private readonly StringBuilder _text = new();

    // The next number of each open list, or null for a list with bullets.
    private readonly Stack<int?> _lists = new();
    private readonly List<ListItem> _items = [];

    private bool _spacePending;
    private bool _cellPending;
    private bool _isInJoinedCell;

    /// <summary>1 to 6 inside a heading, otherwise 0.</summary>
    public int HeadingLevel { get; set; }

    public bool IsPreformatted { get; set; }

    /// <param name="html">Text as written in the page, with entities.</param>
    public void Append(string html)
    {
        // Decode first: a non-breaking space is whitespace only once it is no longer "&nbsp;".
        var text = WebUtility.HtmlDecode(html);
        if (IsPreformatted)
        {
            _text.Append(text);
            return;
        }

        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                _spacePending = true;
                continue;
            }

            AppendSeparator();
            _text.Append(character);
        }
    }

    public void AppendSpace() => _spacePending = true;

    /// <param name="isJoined">True when the cell shares a line with the other cells of its row.</param>
    public void StartCell(bool isJoined)
    {
        if (!isJoined)
        {
            EndBlock();
        }

        _isInJoinedCell = isJoined;
    }

    public void EndCell()
    {
        if (!_isInJoinedCell)
        {
            EndBlock();
        }

        _isInJoinedCell = false;
        _cellPending = true;
    }

    public void BreakLine()
    {
        if (_isInJoinedCell)
        {
            _spacePending = true;
        }
        else if (IsPreformatted || !IsAtLineStart)
        {
            _text.Append('\n');
        }
    }

    public void StartList(int? firstNumber) => _lists.Push(firstNumber);

    public void EndList() => _lists.TryPop(out _);

    public void StartListItem()
    {
        var marker = "- ";
        if (_lists.TryPop(out var number))
        {
            _lists.Push(number + 1);
            marker = number is null ? marker : $"{number}. ";
        }

        _items.Add(new ListItem(marker));
    }

    public void EndListItem()
    {
        if (_items.Count > 0)
        {
            _items.RemoveAt(_items.Count - 1);
        }
    }

    public void EndBlock()
    {
        if (_isInJoinedCell)
        {
            _spacePending = true;
            return;
        }

        var text = IsPreformatted
            ? _text.Replace("\r\n", "\n").ToString().TrimEnd().TrimStart('\n')
            : _text.ToString().TrimEnd('\n');
        _text.Clear();
        _spacePending = false;
        _cellPending = false;

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // An item without text of its own shows no marker, so it does not move the items inside it.
        var indent = _items.Where(item => item.IsMarkerUsed).Sum(item => item.Marker.Length);
        var marker = "";
        if (_items is [.., { IsMarkerUsed: false } current])
        {
            marker = current.Marker;
            current.IsMarkerUsed = true;
        }

        var kind = IsPreformatted ? BlockKind.Preformatted : HeadingLevel > 0 ? BlockKind.Heading : BlockKind.Paragraph;
        _blocks.Add(new TextBlock(kind, text, kind == BlockKind.Heading ? HeadingLevel : 0, marker, indent));
    }

    public IReadOnlyList<TextBlock> Build()
    {
        // Reading can stop in the middle of a cell.
        _isInJoinedCell = false;
        EndBlock();
        return _blocks;
    }

    private bool IsAtLineStart => _text.Length == 0 || _text[^1] == '\n';

    private void AppendSeparator()
    {
        if (!IsAtLineStart)
        {
            _text.Append(_cellPending ? " | " : _spacePending ? " " : "");
        }

        _spacePending = false;
        _cellPending = false;
    }

    private sealed class ListItem(string marker)
    {
        public string Marker { get; } = marker;

        public bool IsMarkerUsed { get; set; }
    }
}
