namespace ConsoleWebScraper.Interfaces;

public interface IWebScraperService
{
    Task SaveUrlsToDoc(string? fileName, IReadOnlyList<Uri> links);
    Task SaveContentToDoc(string? fileName, string htmlContent);
    Task SaveImagesToDoc(string? fileName, string htmlContent, string baseUrl);
}
