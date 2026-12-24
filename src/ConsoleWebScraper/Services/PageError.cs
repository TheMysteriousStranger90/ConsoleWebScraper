namespace ConsoleWebScraper.Services;

internal enum PageError
{
    /// <summary>No usable answer: DNS, connection, timeout or a broken response.</summary>
    RequestFailed,

    /// <summary>The server answered with a status other than 2xx.</summary>
    HttpStatus,

    /// <summary>The answer is not an HTML page this app can handle.</summary>
    Rejected
}
