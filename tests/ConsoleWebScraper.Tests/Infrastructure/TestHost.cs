using ConsoleWebScraper.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Tests.Infrastructure;

/// <summary>The real services of the app, with short timeouts and without console output.</summary>
internal static class TestHost
{
    public static ScraperLimits FastLimits { get; } = new() { RetryDelay = TimeSpan.FromMilliseconds(1) };

    public static IHost Create(ScraperLimits? limits = null) =>
        AppHost.Build(services =>
        {
            services.AddLogging(logging => logging.ClearProviders());
            services.AddSingleton(limits ?? FastLimits);
        });
}
