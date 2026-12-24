using ConsoleWebScraper.Services;
using ConsoleWebScraper.Tests.Infrastructure;

namespace ConsoleWebScraper.Tests.Services;

public sealed class ResultWriterTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task WriteAsync_WithLinksAndText_WritesOneEntryPerLine()
    {
        await ResultWriter.WriteAsync(
            _folder.FullPath,
            [new("https://example.com/b"), new("http://example.com/a?x=1&y=2#z")],
            [new(BlockKind.Heading, "Title", Level: 1), new(BlockKind.Paragraph, "Привіт\nдруже")],
            ContentFormat.Text,
            Ct);

        Assert.Equal(["https://example.com/b", "http://example.com/a?x=1&y=2#z"], await ReadLinesAsync("List.txt"));
        Assert.Equal(["Title", "Привіт", "друже"], await ReadLinesAsync("Content.txt"));
    }

    [Fact]
    public async Task WriteAsync_WithNothingFound_WritesEmptyFiles()
    {
        await ResultWriter.WriteAsync(_folder.FullPath, [], [], ContentFormat.Text, Ct);

        Assert.Empty(await ReadLinesAsync("List.txt"));
        Assert.Empty(await ReadLinesAsync("Content.txt"));
    }

    private Task<string[]> ReadLinesAsync(string name) => File.ReadAllLinesAsync(_folder.Combine(name), Ct);
}
