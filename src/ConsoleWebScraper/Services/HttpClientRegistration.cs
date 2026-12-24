using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Polly;

namespace ConsoleWebScraper.Services;

internal static class HttpClientRegistration
{
    private static readonly ProductInfoHeaderValue _userAgent = new(
        "ConsoleWebScraper", typeof(HttpClientRegistration).Assembly.GetName().Version!.ToString(fieldCount: 3));

    public static IServiceCollection AddScraperHttpClients(this IServiceCollection services)
    {
        services.AddSingleton<ScraperLimits>();
        services.AddScraperHttpClient<PageFetcher>();
        services.AddScraperHttpClient<ImageDownloader>();
        return services;
    }

    private static void AddScraperHttpClient<TClient>(this IServiceCollection services) where TClient : class =>
        services
            .AddHttpClient<TClient>(client =>
            {
                client.DefaultRequestHeaders.UserAgent.Add(_userAgent);

                // The resilience handler limits the time to the headers, the clients limit the time for the body.
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .UseSocketsHttpHandler((handler, _) =>
            {
                handler.AutomaticDecompression = DecompressionMethods.All;
                handler.MaxAutomaticRedirections = 10;
                handler.PooledConnectionLifetime = TimeSpan.FromMinutes(2);
            })
            .AddResilienceHandler("scraper", ConfigureRetries);

    // No circuit breaker: it would be shared by all hosts, so one broken CDN would stop the other images.
    private static void ConfigureRetries(
        ResiliencePipelineBuilder<HttpResponseMessage> pipeline, ResilienceHandlerContext context)
    {
        var limits = context.ServiceProvider.GetRequiredService<ScraperLimits>();
        var clock = context.ServiceProvider.GetRequiredService<TimeProvider>();
        var logger = context.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("ConsoleWebScraper.Http");

        pipeline
            .AddTimeout(limits.TotalTimeout)
            .AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = limits.MaxRetries,
                Delay = limits.RetryDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = args => ValueTask.FromResult(
                    HttpClientResiliencePredicates.IsTransient(args.Outcome)
                    && RequestedDelay(args.Outcome.Result, clock) <= limits.MaxRetryAfter),
                OnRetry = args =>
                {
                    var reason = args.Outcome.Exception is { } exception
                        ? HttpFailure.Describe(exception)
                        : $"status {(int)args.Outcome.Result!.StatusCode}";
                    logger.LogWarning(
                        "Attempt {Attempt} failed for {Address} ({Reason}), trying again",
                        args.AttemptNumber + 1,
                        args.Context.GetRequestMessage()?.RequestUri?.AbsoluteUri,
                        reason);
                    return ValueTask.CompletedTask;
                }
            })
            .AddTimeout(limits.AttemptTimeout);
    }

    private static TimeSpan RequestedDelay(HttpResponseMessage? response, TimeProvider clock) =>
        response?.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - clock.GetUtcNow(),
            _ => TimeSpan.Zero
        };
}
