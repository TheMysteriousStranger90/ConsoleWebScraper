namespace ConsoleWebScraper.Services;

internal static class HttpBody
{
    /// <summary>
    /// Copies the body, after decompression. The declared length can be missing or wrong, so the bytes are counted.
    /// </summary>
    /// <returns>False when the body is larger than the limit; the target then holds only a part of it.</returns>
    public static async Task<bool> TryCopyAsync(HttpContent content, Stream target, long maxBytes, CancellationToken ct)
    {
        if (content.Headers.ContentLength > maxBytes)
        {
            return false;
        }

        await using var source = await content.ReadAsStreamAsync(ct);
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await ReadAsync(source, buffer, ct)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                return false;
            }

            await target.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        return true;
    }

    private static async Task<int> ReadAsync(Stream source, byte[] buffer, CancellationToken ct)
    {
        try
        {
            return await source.ReadAsync(buffer, ct);
        }
        catch (InvalidOperationException ex)
        {
            // Brotli reports broken data this way, gzip and deflate throw InvalidDataException.
            throw new InvalidDataException("The compressed response is broken.", ex);
        }
    }
}
