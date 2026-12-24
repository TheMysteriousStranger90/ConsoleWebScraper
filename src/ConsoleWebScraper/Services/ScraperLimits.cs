namespace ConsoleWebScraper.Services;

/// <summary>Protects the app from slow, huge or malicious sites. Tests use smaller values.</summary>
internal sealed record ScraperLimits
{
    public long MaxPageBytes { get; init; } = 20 * 1024 * 1024;

    public long MaxImageBytes { get; init; } = 50 * 1024 * 1024;

    /// <summary>The parser slows down quadratically with depth. Browsers stop at 512 levels.</summary>
    public int MaxNestingDepth { get; init; } = 1000;

    /// <summary>Some markup, such as thousands of unclosed list items, takes the parser quadratic time.</summary>
    public TimeSpan ParseTimeout { get; init; } = TimeSpan.FromSeconds(30);

    public int MaxParallelImages { get; init; } = 5;

    /// <summary>Time to get the response headers, for one attempt.</summary>
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Time to get the response headers, with all retries and pauses.</summary>
    public TimeSpan TotalTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Time to read the response body.</summary>
    public TimeSpan BodyTimeout { get; init; } = TimeSpan.FromSeconds(60);

    public int MaxRetries { get; init; } = 2;

    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>When the server asks to wait longer than this, there is no retry.</summary>
    public TimeSpan MaxRetryAfter { get; init; } = TimeSpan.FromSeconds(10);
}
