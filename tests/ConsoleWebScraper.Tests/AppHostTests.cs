using ConsoleWebScraper.Commands;
using ConsoleWebScraper.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Tests;

[Collection(nameof(ConsoleCollection))]
public sealed class AppHostTests
{
    [Fact]
    public void Build_ByDefault_CanCreateTheCommand()
    {
        using var host = AppHost.Build();

        var handler = host.Services.GetRequiredService<ScrapeHandler>();

        Assert.NotNull(handler);
    }

    [Fact]
    public void Build_WithOverride_UsesTheReplacedService()
    {
        var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();

        using var host = AppHost.Build(services => services.AddSingleton<TimeProvider>(clock));

        Assert.Same(clock, host.Services.GetRequiredService<TimeProvider>());
    }

    [Theory]
    [InlineData(LogLevel.Information)]
    [InlineData(LogLevel.Error)]
    public void Build_WhenLogging_WritesToStandardErrorOnly(LogLevel level)
    {
        var (output, error) = (Console.Out, Console.Error);
        using var capturedOutput = new StringWriter();
        using var capturedError = new StringWriter();
        try
        {
            Console.SetOut(capturedOutput);
            Console.SetError(capturedError);
            // Disposing the host flushes the console logger.
            using (var host = AppHost.Build())
            {
                host.Services.GetRequiredService<ILogger<AppHostTests>>().Log(level, "hello from the log");
            }
        }
        finally
        {
            Console.SetOut(output);
            Console.SetError(error);
        }

        Assert.Empty(capturedOutput.ToString());
        Assert.Contains("hello from the log", capturedError.ToString());
    }
}
