namespace ConsoleWebScraper.Services;

/// <param name="Address">Where to download the image from.</param>
/// <param name="Name">Safe file name, unique within the page, without an image extension.</param>
/// <param name="Extension">Image extension from the address, or null when the address has none.</param>
internal sealed record ImageFile(Uri Address, string Name, string? Extension);
