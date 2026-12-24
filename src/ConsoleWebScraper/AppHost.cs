using ConsoleWebScraper.Commands;
using ConsoleWebScraper.Logging;
using ConsoleWebScraper.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace ConsoleWebScraper;

/// <summary>Builds the services of one command. The host is never started: the app runs to completion by itself.</summary>
internal static class AppHost
{
    /// <param name="configure">Runs last, so tests can replace services.</param>
    public static IHost Build(Action<IServiceCollection>? configure = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            // Settings come from the install folder, never from the folder the user happens to be in.
            ContentRootPath = AppContext.BaseDirectory
        });

        ConfigureLogging(builder);

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScraperHttpClients();
        builder.Services.AddSingleton(_ => OutputSettings.Default());
        builder.Services.AddTransient<OutputFolder>();
        builder.Services.AddTransient<ScrapeHandler>();
        configure?.Invoke(builder.Services);

        return builder.Build();
    }

    private static void ConfigureLogging(HostApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();

        // One line per request and per retry step is noise here; HttpClientRegistration logs the retries.
        builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
        builder.Logging.AddFilter("Polly", LogLevel.None);

        // stdout is for results only, so every level goes to stderr.
        builder.Logging.AddSimpleConsole(options =>
        {
            options.SingleLine = true;
            options.ColorBehavior = Console.IsErrorRedirected ? LoggerColorBehavior.Disabled : LoggerColorBehavior.Default;
        });
        builder.Services.Configure<ConsoleLoggerOptions>(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

        // Registered as itself too: the code that creates the output folder calls Open.
        builder.Services.AddSingleton<FileLoggerProvider>();
        builder.Services.AddSingleton<ILoggerProvider>(services => services.GetRequiredService<FileLoggerProvider>());
    }
}
