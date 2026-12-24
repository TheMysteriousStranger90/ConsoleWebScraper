using ConsoleWebScraper.Services;

namespace ConsoleWebScraper.Commands;

/// <param name="Url">Address typed by the user, not checked yet.</param>
/// <param name="Folder">Null for a new folder in the default place.</param>
/// <param name="Force">Allows a folder that is not empty.</param>
/// <param name="Format">How to write the text of the page.</param>
/// <param name="Parts">What to save.</param>
internal sealed record ScrapeOptions(string Url, string? Folder, bool Force, ContentFormat Format, ContentParts Parts);
