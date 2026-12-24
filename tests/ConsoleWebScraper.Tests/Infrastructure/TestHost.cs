using ConsoleWebScraper.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace ConsoleWebScraper.Tests.Infrastructure;

/// <summary>The real services of the app, with short timeouts and without console output.</summary>
internal static class TestHost
{
    public static ScraperLimits FastLimits { get; } = new() { RetryDelay = TimeSpan.FromMilliseconds(1) };

    public static IHost Create(ScraperLimits? limits = null) => AppHost.Build(services => Configure(services, limits));

    public static void Configure(IServiceCollection services, ScraperLimits? limits = null)
    {
        services.AddLogging(logging => logging.AddFilter<ConsoleLoggerProvider>(category: null, LogLevel.None));
        services.AddSingleton(limits ?? FastLimits);
    }
}
