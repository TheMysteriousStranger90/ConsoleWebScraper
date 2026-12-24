using ConsoleWebScraper.Logging;
using ConsoleWebScraper.Services;
using HtmlAgilityPack;
using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Presentation;

internal sealed class Controller(
    WebScraperService webScraperService,
    FileLoggerProvider logFile,
    TimeProvider clock,
    ILogger<Controller> logger)
{
    private readonly HttpClient _client = new();

    public async Task<string> ScrapeAsync()
    {
        var folder = CreateOutputFolder();
        Console.WriteLine("Please enter a valid URL: ");
        Console.WriteLine("\n");

        var url = Console.ReadLine();
        string html;
        IReadOnlyList<Uri> links;
        IReadOnlyList<Uri> images;

        try
        {
            using var response = await _client.GetAsync(url);
            html = await response.Content.ReadAsStringAsync();

            var document = new HtmlDocument();
            document.LoadHtml(html);

            // HttpClient always sets the request; after a redirect it holds the final address.
            var pageUri = response.RequestMessage!.RequestUri!;
            var baseUri = DocumentBase.Resolve(document, pageUri);
            links = LinkExtractor.Extract(document, baseUri);
            images = ImageExtractor.Extract(document, baseUri);
        }
        catch (InvalidOperationException)
        {
            Console.WriteLine("The URL you entered is not valid. Please try again.");
            return await ScrapeAsync();
        }

        await webScraperService.SaveUrlsToDoc(Path.Combine(folder, "List.txt"), links);
        await webScraperService.SaveContentToDoc(Path.Combine(folder, "Content.txt"), html);
        await webScraperService.SaveImagesToDoc(Path.Combine(folder, "Images"), images);

        await Task.Delay(1000);
        Console.Clear();

        return "Created";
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
