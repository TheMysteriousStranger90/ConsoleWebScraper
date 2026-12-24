namespace ConsoleWebScraper;

/// <summary>Scripts depend on these numbers: never change the meaning of a published code.</summary>
internal static class ExitCodes
{
    /// <summary>The page was saved, even if some of its images were not.</summary>
    public const int Success = 0;

    /// <summary>Wrong arguments or an unexpected error. System.CommandLine uses the same code.</summary>
    public const int Failure = 1;

    /// <summary>The address is not an absolute http or https URL.</summary>
    public const int InvalidUrl = 2;

    /// <summary>The output folder is not empty, or cannot be written.</summary>
    public const int OutputUnavailable = 3;

    /// <summary>No answer from the site: DNS, connection or timeout.</summary>
    public const int RequestFailed = 4;

    /// <summary>The site answered with a status other than 2xx.</summary>
    public const int HttpError = 5;

    /// <summary>The answer is not an HTML page, or the page is too large or too complex.</summary>
    public const int PageRejected = 6;

    /// <summary>Stopped with Ctrl+C: 128 + SIGINT, the shell convention.</summary>
    public const int Cancelled = 130;
}
