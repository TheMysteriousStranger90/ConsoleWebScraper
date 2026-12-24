namespace ConsoleWebScraper.Services;

/// <summary>One piece of text that a browser shows on its own lines: a paragraph, a heading, a table row.</summary>
/// <param name="Kind">How the page marks the text.</param>
/// <param name="Text">Decoded text. It has line breaks only where the page asks for them.</param>
/// <param name="Level">1 to 6 for a heading, otherwise 0.</param>
/// <param name="Marker">"- " or "1. " when the block starts a list item, otherwise empty.</param>
/// <param name="Indent">Width of the markers of the surrounding list items.</param>
internal sealed record TextBlock(BlockKind Kind, string Text, int Level = 0, string Marker = "", int Indent = 0);
