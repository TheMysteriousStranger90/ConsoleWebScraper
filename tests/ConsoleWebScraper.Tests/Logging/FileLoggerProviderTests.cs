using ConsoleWebScraper.Logging;
using ConsoleWebScraper.Tests.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace ConsoleWebScraper.Tests.Logging;

public sealed class FileLoggerProviderTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero));
    private readonly FileLoggerProvider _provider;
    private readonly ILogger _logger;

    public FileLoggerProviderTests()
    {
        _clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(2), "test", "test"));
        _provider = new FileLoggerProvider(_clock);
        _logger = _provider.CreateLogger("Test");
    }

    private string LogPath => _folder.Combine("scraper.log");

    public void Dispose()
    {
        _provider.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public void Log_WithOpenFile_WritesLocalTimeLevelAndMessage()
    {
        _provider.Open(LogPath);

        _logger.LogWarning("Skipped {Image}", "logo.png");

        Assert.Equal(["[2026-03-04 07:06:07] [Warning] Skipped logo.png"], ReadLines(LogPath));
    }

    [Fact]
    public void Log_WithException_WritesItsText()
    {
        _provider.Open(LogPath);

        _logger.LogError(new InvalidOperationException("boom"), "Failed");

        Assert.Equal(
            ["[2026-03-04 07:06:07] [Error] Failed", "System.InvalidOperationException: boom"],
            ReadLines(LogPath));
    }

    [Fact]
    public void Open_WithEarlierMessages_WritesThemFirstWithTheirOwnTime()
    {
        _logger.LogInformation("before");
        _clock.Advance(TimeSpan.FromSeconds(3));

        _provider.Open(LogPath);
        _logger.LogInformation("after");

        Assert.Equal(
            ["[2026-03-04 07:06:07] [Information] before", "[2026-03-04 07:06:10] [Information] after"],
            ReadLines(LogPath));
    }

    [Fact]
    public void Open_WithAnotherPath_ContinuesInTheNewFile()
    {
        var secondPath = _folder.Combine("second.log");
        _provider.Open(LogPath);
        _logger.LogInformation("one");

        _provider.Open(secondPath);
        _logger.LogInformation("two");

        Assert.EndsWith("one", Assert.Single(ReadLines(LogPath)));
        Assert.EndsWith("two", Assert.Single(ReadLines(secondPath)));
    }

    [Fact]
    public void Log_FromManyThreads_KeepsEveryLineWhole()
    {
        _provider.Open(LogPath);

        Parallel.For(0, 1000, number => _logger.LogInformation("message {Number} end", number));

        var expected = Enumerable.Range(0, 1000).Select(number => $"[2026-03-04 07:06:07] [Information] message {number} end");
        Assert.Equal(expected.Order(StringComparer.Ordinal), ReadLines(LogPath).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Log_AfterDispose_DoesNotThrow()
    {
        _provider.Open(LogPath);
        _provider.Dispose();

        _logger.LogInformation("late");

        Assert.Empty(ReadLines(LogPath));
    }

    // The provider still holds the file, so open it the way a log viewer would.
    private static string[] ReadLines(string path)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return reader.ReadToEnd().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    }
}
