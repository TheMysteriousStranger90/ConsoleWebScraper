using ConsoleWebScraper.Services;
using ConsoleWebScraper.Tests.Infrastructure;

namespace ConsoleWebScraper.Tests.Services;

public sealed class ResultWriterTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Write_WithLinksAndText_WritesOneEntryPerLine()
    {
        await ResultWriter.WriteLinksAsync(
            _folder.FullPath, [new(new("https://example.com/b"), "B"), new(new("http://example.com/a?x=1&y=2#z"), "")], Ct);
        await ResultWriter.WriteTextAsync(
            _folder.FullPath,
            [new(BlockKind.Heading, "Title", Level: 1), new(BlockKind.Paragraph, "Привіт\nдруже")],
            ContentFormat.Text,
            Ct);

        Assert.Equal(["https://example.com/b", "http://example.com/a?x=1&y=2#z"], await ReadLinesAsync("List.txt"));
        Assert.Equal(["Title", "Привіт", "друже"], await ReadLinesAsync("Content.txt"));
    }

    [Fact]
    public async Task Write_WithNothingFound_WritesEmptyFiles()
    {
        await ResultWriter.WriteLinksAsync(_folder.FullPath, [], Ct);
        await ResultWriter.WriteTextAsync(_folder.FullPath, [], ContentFormat.Text, Ct);

        Assert.Empty(await ReadLinesAsync("List.txt"));
        Assert.Empty(await ReadLinesAsync("Content.txt"));
    }

    private Task<string[]> ReadLinesAsync(string name) => File.ReadAllLinesAsync(_folder.Combine(name), Ct);
}
