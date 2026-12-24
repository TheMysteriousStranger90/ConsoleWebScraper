using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Services;

/// <summary>Downloads images into a folder. One failed image never stops the others.</summary>
internal sealed class ImageDownloader(HttpClient http, ScraperLimits limits, ILogger<ImageDownloader> logger)
{
    /// <param name="images">Addresses without repeats, in the order of the page.</param>
    /// <param name="folder">Created if it does not exist.</param>
    /// <param name="ct">Stops all downloads.</param>
    /// <returns>One result per image, in the same order.</returns>
    public async Task<IReadOnlyList<ImageResult>> DownloadAllAsync(IReadOnlyList<Uri> images, string folder, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        var files = ImageFileNames.Assign(images);
        var results = new ImageResult[files.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, files.Count),
            new ParallelOptions { MaxDegreeOfParallelism = limits.MaxParallelImages, CancellationToken = ct },
            async (index, token) => results[index] = await DownloadAsync(files[index], folder, token));
        return results;
    }

    private async Task<ImageResult> DownloadAsync(ImageFile image, string folder, CancellationToken ct)
    {
        string? problem;
        string? fileName = null;
        try
        {
            using var response = await http.GetAsync(image.Address, HttpCompletionOption.ResponseHeadersRead, ct);
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            fileName = image.Name + (image.Extension ?? ImageFileNames.ExtensionFor(mediaType));
            problem = FindProblem(response, mediaType, image)
                ?? await SaveAsync(response.Content, Path.Combine(folder, fileName), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            problem = HttpFailure.Describe(ex);
        }

        if (problem is not null)
        {
            logger.LogWarning("Skipped {Address}: {Problem}", image.Address.AbsoluteUri, problem);
            return new ImageResult(image.Address, FileName: null, problem);
        }

        logger.LogInformation("Downloaded {FileName}", fileName);
        return new ImageResult(image.Address, fileName, Problem: null);
    }

    /// <returns>Null when the image was saved, otherwise the problem.</returns>
    private async Task<string?> SaveAsync(HttpContent content, string filePath, CancellationToken ct)
    {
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
