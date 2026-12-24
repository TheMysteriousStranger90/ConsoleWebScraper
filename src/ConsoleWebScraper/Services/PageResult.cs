using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

internal abstract record PageResult
{
    private PageResult()
    {
    }

    /// <param name="FinalUri">The address after redirects.</param>
    /// <param name="Document">The parsed page.</param>
    internal sealed record Success(Uri FinalUri, HtmlDocument Document) : PageResult;

    internal sealed record Failure(PageError Error, string Message) : PageResult;
}
