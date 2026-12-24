using ConsoleWebScraper.Logging;
using ConsoleWebScraper.Services;
using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Commands;

internal sealed class ScrapeHandler(
    PageFetcher pageFetcher,
    ImageDownloader imageDownloader,
    OutputFolder outputFolder,
    FileLoggerProvider logFile,
    ILogger<ScrapeHandler> logger)
{
    /// <param name="options">What the user asked for.</param>
    /// <param name="output">Receives the path of the result, and nothing else.</param>
    /// <param name="ct">Cancelled by Ctrl+C.</param>
    /// <returns>One of <see cref="ExitCodes"/>.</returns>
    public async Task<int> RunAsync(ScrapeOptions options, TextWriter output, CancellationToken ct)
    {
        try
        {
            if (PageAddress.Parse(options.Url) is not { } pageUrl)
            {
                logger.LogError("Not a valid http or https address: {Url}", options.Url);
                return ExitCodes.InvalidUrl;
            }

            // Look before the download, so that a busy folder costs no requests.
            if (options is { Folder: not null, Force: false } && OutputFolder.IsInUse(options.Folder))
            {
                logger.LogError("{Folder} is not empty. Choose another folder or add --force", options.Folder);
                return ExitCodes.OutputUnavailable;
            }

            logger.LogInformation("Scraping {Url}", pageUrl.AbsoluteUri);
            return await pageFetcher.FetchAsync(pageUrl, ct) switch
            {
                PageResult.Success page => await SaveAsync(page, options, output, ct),
                PageResult.Failure failure => Report(failure),
                var other => throw new InvalidOperationException($"Unknown result {other.GetType()}")
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            logger.LogWarning("Cancelled");
            return ExitCodes.Cancelled;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Network errors never get here: the clients report them as results.
            logger.LogError("Cannot use the output folder: {Reason}", ex.Message);
            return ExitCodes.OutputUnavailable;
        }
    }

    private async Task<int> SaveAsync(
        PageResult.Success page, ScrapeOptions options, TextWriter output, CancellationToken ct)
    {
        var baseUri = DocumentBase.Resolve(page.Document, page.FinalUri);
        var folder = outputFolder.Create(options.Folder);
        logFile.Open(Path.Combine(folder, OutputFolder.LogFile));

        if (options.Parts.HasFlag(ContentParts.Links))
        {
            var links = LinkExtractor.Extract(page.Document, baseUri);
            await ResultWriter.WriteLinksAsync(folder, links, ct);
            logger.LogInformation("Saved {Count} links", links.Count);
        }

        if (options.Parts.HasFlag(ContentParts.Text))
        {
            await ResultWriter.WriteTextAsync(folder, TextExtractor.Extract(page.Document), options.Format, ct);
            logger.LogInformation("Saved the page text");
        }

        if (options.Parts.HasFlag(ContentParts.Images))
        {
            var images = ImageExtractor.Extract(page.Document, baseUri);
            var saved = await imageDownloader.DownloadAllAsync(images, Path.Combine(folder, OutputFolder.ImagesFolder), ct);
            logger.LogInformation("Saved {Saved} of {Total} images", saved, images.Count);
        }

        await output.WriteLineAsync(folder);
        return ExitCodes.Success;
    }

    private int Report(PageResult.Failure failure)
    {
        logger.LogError("{Message}", failure.Message);
        return failure.Error switch
        {
            PageError.RequestFailed => ExitCodes.RequestFailed,
            PageError.HttpStatus => ExitCodes.HttpError,
            PageError.Rejected => ExitCodes.PageRejected,
            _ => ExitCodes.Failure
        };
    }
}
