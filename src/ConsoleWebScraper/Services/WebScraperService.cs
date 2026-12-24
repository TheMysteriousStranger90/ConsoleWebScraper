using System.Net;
using System.Text;
using ConsoleWebScraper.Interfaces;
using ConsoleWebScraper.Logging;

namespace ConsoleWebScraper.Services;

public class WebScraperService : IWebScraperService
{
    private const int MaxParallelDownloads = 5;
    private const long MaxImageBytes = 50 * 1024 * 1024;
    private static readonly TimeSpan _imageTimeout = TimeSpan.FromSeconds(60);

    private readonly HttpClient _httpClient;

    public WebScraperService()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 WebScraper/1.0");
    }

    public async Task SaveUrlsToDoc(string? fileName, IReadOnlyList<Uri> links)
    {
        try
        {
            await File.WriteAllLinesAsync(fileName, links.Select(link => link.AbsoluteUri));
            Logger.Log($"Saved {links.Count} URLs to {fileName}", LogLevel.Success);
        }
        catch (Exception ex)
        {
            Logger.Log($"Error saving URLs: {ex.Message}", LogLevel.Error);
            throw;
        }
    }

    public async Task SaveContentToDoc(string? fileName, string htmlContent)
    {
        try
        {
            var doc = new HtmlAgilityPack.HtmlDocument();
            doc.LoadHtml(htmlContent);

            await File.WriteAllLinesAsync(fileName, TextExtractor.Extract(doc), Encoding.UTF8);
            Logger.Log($"Content saved to {fileName}", LogLevel.Success);
        }
        catch (Exception ex)
        {
            Logger.Log($"Error saving content: {ex.Message}", LogLevel.Error);
            throw;
        }
    }

    public Task SaveImagesToDoc(string folder, IReadOnlyList<Uri> images) =>
        Parallel.ForEachAsync(
            ImageFileNames.Assign(images),
            new ParallelOptions { MaxDegreeOfParallelism = MaxParallelDownloads },
            async (image, _) => await DownloadImageAsync(image, folder));

    private async Task DownloadImageAsync(ImageFile image, string folder)
    {
        try
        {
            // HttpClient.Timeout covers only the headers here, so the whole download gets its own limit.
            using var timeout = new CancellationTokenSource(_imageTimeout);
            using var response = await _httpClient.GetAsync(
                image.Address, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (FindProblem(response, mediaType, image) is { } problem)
            {
                Logger.Log($"Skipped {image.Address}: {problem}", LogLevel.Warning);
                return;
            }

            var fileName = image.Name + (image.Extension ?? ImageFileNames.ExtensionFor(mediaType));
            var filePath = Path.Combine(folder, fileName);
            var partialPath = filePath + ".part";
            try
            {
                if (!await TrySaveAsync(response.Content, partialPath, timeout.Token))
                {
                    Logger.Log($"Skipped {image.Address}: larger than {MaxImageBytes} bytes", LogLevel.Warning);
                    return;
                }

                File.Move(partialPath, filePath, overwrite: true);
                Logger.Log($"Downloaded {fileName}", LogLevel.Success);
            }
            finally
            {
                File.Delete(partialPath);
            }
        }
        catch (Exception ex)
        {
            // One failed image must not stop the others.
            Logger.Log($"Error downloading {image.Address}: {ex.Message}", LogLevel.Error);
        }
    }

    private static string? FindProblem(HttpResponseMessage response, string? mediaType, ImageFile image)
    {
        if (!response.IsSuccessStatusCode)
        {
            return $"status {(int)response.StatusCode}";
        }

        if (response.Content.Headers.ContentLength > MaxImageBytes)
        {
            return $"larger than {MaxImageBytes} bytes";
        }

        return IsImage(mediaType, image) ? null : $"not an image ({mediaType ?? "no content type"})";
    }

    // Servers often send images with a missing, generic or misspelled type such as "application/jpg".
    // Trust the extension in the address then, unless the type says it is a document: usually an error or login page.
    private static bool IsImage(string? mediaType, ImageFile image) =>
        mediaType is null
            ? image.Extension is not null
            : mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                || (image.Extension is not null && !IsDocument(mediaType));

    private static bool IsDocument(string mediaType) =>
        mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
        || mediaType.EndsWith("json", StringComparison.OrdinalIgnoreCase)
        || mediaType.EndsWith("xml", StringComparison.OrdinalIgnoreCase);

    /// <returns>False when the content is larger than the limit. The declared length can be missing or wrong.</returns>
    private static async Task<bool> TrySaveAsync(HttpContent content, string path, CancellationToken ct)
    {
        await using var source = await content.ReadAsStreamAsync(ct);
        await using var target = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 0, useAsync: true);

        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > MaxImageBytes)
            {
                return false;
            }

            await target.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        return true;
    }
}
