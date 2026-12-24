namespace ConsoleWebScraper.Services;

/// <param name="Address">Absolute address.</param>
/// <param name="Text">What the reader sees, or an empty string, for example when the link is a picture.</param>
internal sealed record PageLink(Uri Address, string Text);
