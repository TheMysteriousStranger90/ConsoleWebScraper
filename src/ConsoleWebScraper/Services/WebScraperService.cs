using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Services;

internal sealed class WebScraperService(ILogger<WebScraperService> logger)
{
    private const int MaxParallelDownloads = 5;
    private const long MaxImageBytes = 50 * 1024 * 1024;
    private static readonly TimeSpan _imageTimeout = TimeSpan.FromSeconds(60);

    private readonly HttpClient _httpClient = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    })
    {
        Timeout = TimeSpan.FromSeconds(30),
        DefaultRequestHeaders = { { "User-Agent", "Mozilla/5.0 WebScraper/1.0" } }
    };

    public async Task SaveUrlsToDoc(string path, IReadOnlyList<Uri> links)
    {
        await File.WriteAllLinesAsync(path, links.Select(link => link.AbsoluteUri));
        logger.LogInformation("Saved {Count} URLs to {Path}", links.Count, path);
    }

    public async Task SaveContentToDoc(string path, string htmlContent)
    {
        var doc = new HtmlAgilityPack.HtmlDocument();
        doc.LoadHtml(htmlContent);

        await File.WriteAllLinesAsync(path, TextExtractor.Extract(doc), Encoding.UTF8);
        logger.LogInformation("Content saved to {Path}", path);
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
                logger.LogWarning("Skipped {Address}: {Problem}", image.Address.AbsoluteUri, problem);
                return;
            }

            var fileName = image.Name + (image.Extension ?? ImageFileNames.ExtensionFor(mediaType));
            var filePath = Path.Combine(folder, fileName);
            var partialPath = filePath + ".part";
            try
            {
                if (!await TrySaveAsync(response.Content, partialPath, timeout.Token))
                {
                    logger.LogWarning("Skipped {Address}: larger than {Limit} bytes", image.Address.AbsoluteUri, MaxImageBytes);
                    return;
                }

                File.Move(partialPath, filePath, overwrite: true);
                logger.LogInformation("Downloaded {FileName}", fileName);
            }
            finally
            {
                File.Delete(partialPath);
            }
        }
        catch (Exception ex)
        {
            // One failed image must not stop the others.
            logger.LogError("Error downloading {Address}: {Reason}", image.Address.AbsoluteUri, ex.Message);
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
