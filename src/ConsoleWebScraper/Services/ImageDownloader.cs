using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Services;

/// <summary>Downloads images into a folder. One failed image never stops the others.</summary>
internal sealed class ImageDownloader(HttpClient http, ScraperLimits limits, ILogger<ImageDownloader> logger)
{
    /// <param name="images">Addresses without repeats, in the order of the page.</param>
    /// <param name="folder">Created if it does not exist.</param>
    /// <param name="ct">Stops all downloads.</param>
    /// <returns>How many images were saved.</returns>
    public async Task<int> DownloadAllAsync(IReadOnlyList<Uri> images, string folder, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        var saved = 0;
        await Parallel.ForEachAsync(
            ImageFileNames.Assign(images),
            new ParallelOptions { MaxDegreeOfParallelism = limits.MaxParallelImages, CancellationToken = ct },
            async (image, token) =>
            {
                if (await TryDownloadAsync(image, folder, token))
                {
                    Interlocked.Increment(ref saved);
                }
            });
        return saved;
    }

    private async Task<bool> TryDownloadAsync(ImageFile image, string folder, CancellationToken ct)
    {
        string? problem;
        try
        {
            using var response = await http.GetAsync(image.Address, HttpCompletionOption.ResponseHeadersRead, ct);
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            problem = FindProblem(response, mediaType, image)
                ?? await SaveAsync(response.Content, image, mediaType, folder, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            problem = HttpFailure.Describe(ex);
        }

        if (problem is not null)
        {
            logger.LogWarning("Skipped {Address}: {Problem}", image.Address.AbsoluteUri, problem);
        }

        return problem is null;
    }

    /// <returns>Null when the image was saved, otherwise the problem.</returns>
    private async Task<string?> SaveAsync(
        HttpContent content, ImageFile image, string? mediaType, string folder, CancellationToken ct)
    {
        var fileName = image.Name + (image.Extension ?? ImageFileNames.ExtensionFor(mediaType));
        var filePath = Path.Combine(folder, fileName);
        var partialPath = filePath + ".part";

        using var bodyTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        bodyTimeout.CancelAfter(limits.BodyTimeout);
        try
        {
            await using (var file = new FileStream(
                partialPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 0, useAsync: true))
            {
                if (!await HttpBody.TryCopyAsync(content, file, limits.MaxImageBytes, bodyTimeout.Token))
                {
                    return $"larger than {limits.MaxImageBytes} bytes";
                }
            }

            File.Move(partialPath, filePath, overwrite: true);
            logger.LogInformation("Downloaded {FileName}", fileName);
            return null;
        }
        finally
        {
            File.Delete(partialPath);
        }
    }

    private static string? FindProblem(HttpResponseMessage response, string? mediaType, ImageFile image)
    {
        if (!response.IsSuccessStatusCode)
        {
            return $"status {(int)response.StatusCode}";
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
}
