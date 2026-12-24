using ConsoleWebScraper.Commands;
using ConsoleWebScraper.Tests.Infrastructure;

namespace ConsoleWebScraper.Tests.Commands;

// The menu sets console colors, which are shared by the whole process.
[Collection(nameof(ConsoleCollection))]
public sealed class MenuTests
{
    private readonly StringWriter _screen = new();
    private readonly List<string> _scraped = [];

    [Fact]
    public async Task RunAsync_WithScrapeTwice_ScrapesBothAndReturnsToTheMenu()
    {
        await RunAsync(keys: "110", input: "https://a.test/\nhttps://b.test/\n");

        Assert.Equal(["https://a.test/", "https://b.test/"], _scraped);
        Assert.Equal(3, _screen.ToString().Split("1 --> Activate command").Length - 1);
        Assert.Contains("Created", _screen.ToString());
    }

    [Fact]
    public async Task RunAsync_WithInvalidUrl_AsksAgain()
    {
        await RunAsync(keys: "10", input: "example.com\n\nhttps://a.test/\n");

        Assert.Equal(["https://a.test/"], _scraped);
        Assert.Equal(2, _screen.ToString().Split("not valid").Length - 1);
    }

    [Theory]
    [InlineData(ExitCodes.HttpError, "Failed")]
    [InlineData(ExitCodes.Cancelled, "Cancelled")]
    public async Task RunAsync_WhenTheScrapeDoesNotSucceed_SaysSoAndContinues(int exitCode, string message)
    {
        await RunAsync(keys: "110", input: "https://a.test/\nhttps://b.test/\n", exitCode);

        Assert.Equal(2, _scraped.Count);
        Assert.Contains(message, _screen.ToString());
        Assert.DoesNotContain("Created", _screen.ToString());
    }

    [Fact]
    public async Task RunAsync_WithUnknownKey_ShowsTheMenuAgain()
    {
        await RunAsync(keys: "x0", input: "");

        Assert.Contains("Unknown command.", _screen.ToString());
        Assert.Empty(_scraped);
    }

    [Fact]
    public async Task RunAsync_WhenTheInputEnds_Stops()
    {
        await RunAsync(keys: "1", input: "example.com\n");

        Assert.Empty(_scraped);
    }

    private Task RunAsync(string keys, string input, int exitCode = ExitCodes.Success)
    {
        var pressed = new Queue<char>(keys);
        return new Menu(
            new StringReader(input),
            _screen,
            pressed.Dequeue,
            url =>
            {
                _scraped.Add(url.AbsoluteUri);
                return Task.FromResult(exitCode);
            }).RunAsync();
    }
}
