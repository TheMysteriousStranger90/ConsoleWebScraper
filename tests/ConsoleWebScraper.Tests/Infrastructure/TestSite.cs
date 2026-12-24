using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Tests.Infrastructure;

/// <summary>
/// A real HTTP server on a free loopback port. Paths without a registered response return 404.
/// </summary>
internal sealed class TestSite : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, RequestDelegate> _responses = new();
    private readonly ConcurrentQueue<string> _requestedPaths = new();

    private TestSite(WebApplication app) => _app = app;

    public Uri BaseUri => new(_app.Urls.Single());

    public IReadOnlyCollection<string> RequestedPaths => _requestedPaths;

    public static async Task<TestSite> StartAsync(CancellationToken ct)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var site = new TestSite(builder.Build());
        site._app.Run(site.RespondAsync);
        await site._app.StartAsync(ct);
        return site;
    }

    public void Map(string path, RequestDelegate response) => _responses[path] = response;

    public void MapBytes(string path, string contentType, byte[] body) =>
        Map(path, async context =>
        {
            context.Response.ContentType = contentType;
            await context.Response.Body.WriteAsync(body, context.RequestAborted);
        });

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task RespondAsync(HttpContext context)
    {
        string path = context.Request.Path;
        _requestedPaths.Enqueue(path);

        if (_responses.TryGetValue(path, out var response))
        {
            return response(context);
        }

        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }
}
