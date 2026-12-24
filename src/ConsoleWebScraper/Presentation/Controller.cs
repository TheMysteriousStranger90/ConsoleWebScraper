using ConsoleWebScraper.Logging;
using ConsoleWebScraper.Services;
using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Presentation;

internal sealed class Controller(
    PageFetcher pageFetcher,
    ImageDownloader imageDownloader,
    FileLoggerProvider logFile,
    TimeProvider clock,
    ILogger<Controller> logger)
{
    public async Task<string> ScrapeAsync(CancellationToken ct)
    {
        var folder = CreateOutputFolder();
        if (AskForUrl() is not { } url)
        {
            return "Cancelled";
        }

        var result = await pageFetcher.FetchAsync(url, ct);
        if (result is PageResult.Failure failure)
        {
            logger.LogError("{Message}", failure.Message);
            return "Failed";
        }

        var page = (PageResult.Success)result;
        var baseUri = DocumentBase.Resolve(page.Document, page.FinalUri);
        var links = LinkExtractor.Extract(page.Document, baseUri);
        var images = ImageExtractor.Extract(page.Document, baseUri);

        await ResultWriter.WriteAsync(folder, links, TextExtractor.Extract(page.Document), ct);
        logger.LogInformation("Saved {Count} links and the page text", links.Count);
        var saved = await imageDownloader.DownloadAllAsync(images, Path.Combine(folder, "Images"), ct);
        logger.LogInformation("Saved {Saved} of {Total} images", saved, images.Count);

        await Task.Delay(1000, ct);
        Console.Clear();

        return "Created";
    }

    /// <returns>Null when the input has ended.</returns>
    private static Uri? AskForUrl()
    {
        while (true)
        {
            Console.WriteLine("Please enter a valid URL: ");
            Console.WriteLine("\n");
            if (Console.ReadLine() is not { } line)
            {
                return null;
            }

            if (PageAddress.Parse(line) is { } url)
            {
                return url;
            }

            Console.WriteLine("The URL you entered is not valid. Please try again.");
        }
    }

    private string CreateOutputFolder()
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        var folder = Path.Combine(desktop, "WebScrapperProject", $"{clock.GetLocalNow():yyyyMMddHHmmss}");
        Directory.CreateDirectory(Path.Combine(folder, "Images"));

        logFile.Open(Path.Combine(folder, "scraper.log"));
        logger.LogInformation("Web scraper session started");
        return folder;
    }
}
