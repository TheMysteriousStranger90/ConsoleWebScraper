using HtmlAgilityPack;

namespace ConsoleWebScraper.Services;

/// <summary>Downloads and parses a page. Everything a site can do wrong is a <see cref="PageResult.Failure"/>.</summary>
internal sealed class PageFetcher(HttpClient http, ScraperLimits limits)
{
    public async Task<PageResult> FetchAsync(Uri url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            return await ReadPageAsync(response, ct);
        }
        catch (Exception ex) when (HttpFailure.IsExpected(ex) && !ct.IsCancellationRequested)
        {
            return new PageResult.Failure(PageError.RequestFailed, $"Request failed: {HttpFailure.Describe(ex)}");
        }
    }

    private async Task<PageResult> ReadPageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            return new PageResult.Failure(
                PageError.HttpStatus, $"The server answered with status {(int)response.StatusCode} ({response.StatusCode})");
        }

        var contentType = response.Content.Headers.ContentType;
        if (contentType?.MediaType?.ToLowerInvariant() is not (null or "text/html" or "application/xhtml+xml"))
        {
            return new PageResult.Failure(PageError.Rejected, $"Not an HTML page: {contentType.MediaType}");
        }

        using var bodyTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        bodyTimeout.CancelAfter(limits.BodyTimeout);
        using var body = new MemoryStream();
        if (!await HttpBody.TryCopyAsync(response.Content, body, limits.MaxPageBytes, bodyTimeout.Token))
        {
            return new PageResult.Failure(PageError.Rejected, $"The page is larger than {limits.MaxPageBytes} bytes");
        }

        var html = HtmlDecoder.Decode(body.GetBuffer().AsSpan(0, (int)body.Length), contentType?.CharSet);
        try
        {
            // The parser cannot be interrupted, so stop waiting for it instead. The process ends soon after.
            return await Task.Run(() => Parse(html), CancellationToken.None).WaitAsync(limits.ParseTimeout, ct) is { } document
                // HttpClient always sets the request; after a redirect it holds the final address.
                ? new PageResult.Success(response.RequestMessage!.RequestUri!, document)
                : new PageResult.Failure(PageError.Rejected, $"The page has more than {limits.MaxNestingDepth} nested tags");
        }
        catch (TimeoutException)
        {
            return new PageResult.Failure(
                PageError.Rejected, $"The page is too complex to parse in {limits.ParseTimeout.TotalSeconds} seconds");
        }
    }

    private HtmlDocument? Parse(string html)
    {
        var document = new HtmlDocument { OptionMaxNestedChildNodes = limits.MaxNestingDepth };
        try
        {
            document.LoadHtml(html);
            return document;
        }
        catch (Exception ex) when (ex.GetType() == typeof(Exception))
        {
            // The parser reports the depth limit with a plain Exception; it has no type of its own.
            return null;
        }
    }
}
