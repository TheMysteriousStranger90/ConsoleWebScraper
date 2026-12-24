namespace ConsoleWebScraper.Services;

/// <summary>What to save from a page.</summary>
[Flags]
internal enum ContentParts
{
    None = 0,
    Links = 1,
    Text = 2,
    Images = 4,
    All = Links | Text | Images
}
