namespace ConsoleWebScraper.Services;

/// <param name="Address">Where the image comes from.</param>
/// <param name="FileName">Name of the saved file, or null when the image was not saved.</param>
/// <param name="Problem">Why the image was not saved, or null.</param>
internal sealed record ImageResult(Uri Address, string? FileName, string? Problem);
