namespace ConsoleWebScraper.Services;

internal enum BlockKind
{
    Paragraph,
    Heading,

    /// <summary>Text whose spaces and line breaks matter, such as source code.</summary>
    Preformatted
}
