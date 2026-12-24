using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ConsoleWebScraper.Services;
using ConsoleWebScraper.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace ConsoleWebScraper.Tests.Services;

public sealed class PageFetcherTests : IAsyncLifetime
{
    private const string HtmlType = "text/html; charset=utf-8";

    private static readonly ScraperLimits _shortTimeouts = TestHost.FastLimits with
    {
        MaxRetries = 1,
        AttemptTimeout = TimeSpan.FromMilliseconds(300),
        BodyTimeout = TimeSpan.FromMilliseconds(300)
    };

    private TestSite _site = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _site = await TestSite.StartAsync(Ct);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Theory]
    [InlineData("text/html; charset=utf-8")]
    [InlineData("TEXT/HTML")]
    [InlineData("application/xhtml+xml")]
    [InlineData(null)]
    public async Task FetchAsync_WithHtmlPage_ReturnsTheDocument(string? contentType)
    {
        _site.Map("/page", context => WriteAsync(context, contentType, "<p>Привіт</p>"u8.ToArray()));

        var page = Success(await FetchAsync("/page"));

        Assert.Equal("Привіт", page.Document.DocumentNode.InnerText);
        Assert.Equal(new Uri(_site.BaseUri, "/page"), page.FinalUri);
    }

    [Fact]
    public async Task FetchAsync_WithCharsetOnlyInMeta_DecodesThePage()
    {
        byte[] content = [.. "<meta charset=windows-1251><p>"u8, 0xCF, 0xF0, 0xE8, 0xE2, 0xB3, 0xF2];
        _site.MapBytes("/page", "text/html", content);

        var page = Success(await FetchAsync("/page"));

        Assert.Equal("Привіт", page.Document.DocumentNode.InnerText);
    }

    [Fact]
    public async Task FetchAsync_AfterRedirect_ReturnsTheFinalAddress()
    {
        _site.Map("/old", context =>
        {
            context.Response.Redirect("/new/page");
            return Task.CompletedTask;
        });
        _site.MapBytes("/new/page", HtmlType, "<p>moved</p>"u8.ToArray());

        var page = Success(await FetchAsync("/old"));

        Assert.Equal(new Uri(_site.BaseUri, "/new/page"), page.FinalUri);
    }

    [Theory]
    [InlineData("gzip")]
    [InlineData("br")]
    [InlineData("deflate")]
    public async Task FetchAsync_WithCompressedPage_Decompresses(string encoding)
    {
        _site.Map("/page", context =>
        {
            Assert.Contains(encoding, context.Request.Headers.AcceptEncoding.ToString());
            context.Response.Headers.ContentEncoding = encoding;
            return WriteAsync(context, HtmlType, Compress(encoding, "<p>packed</p>"u8.ToArray()));
        });

        var page = Success(await FetchAsync("/page"));

        Assert.Equal("packed", page.Document.DocumentNode.InnerText);
    }

    [Fact]
    public async Task FetchAsync_Always_IdentifiesTheApp()
    {
        string? userAgent = null;
        _site.Map("/page", context =>
        {
            userAgent = context.Request.Headers.UserAgent;
            return WriteAsync(context, HtmlType, "<p>ok</p>"u8.ToArray());
        });

        await FetchAsync("/page");

        Assert.Equal($"ConsoleWebScraper/{AppVersion.Current}", userAgent);
    }

    [Theory]
    [InlineData(404)]
    [InlineData(403)]
    public async Task FetchAsync_WithClientErrorStatus_FailsWithoutRetry(int status)
    {
        _site.Map("/page", context => WriteStatusAsync(context, status));

        var failure = Failure(await FetchAsync("/page"));

        Assert.Equal(PageError.HttpStatus, failure.Error);
        Assert.Contains($"{status}", failure.Message);
        Assert.Single(_site.RequestedPaths);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(503)]
    [InlineData(429)]
    public async Task FetchAsync_WithLastingServerError_FailsAfterTwoRetries(int status)
    {
        _site.Map("/page", context => WriteStatusAsync(context, status));

        var failure = Failure(await FetchAsync("/page"));

        Assert.Equal(PageError.HttpStatus, failure.Error);
        Assert.Equal(3, _site.RequestedPaths.Count);
    }

    [Fact]
    public async Task FetchAsync_WithTemporaryServerError_RetriesAndSucceeds()
    {
        _site.Map("/page", context => _site.RequestedPaths.Count < 3
            ? WriteStatusAsync(context, 503)
            : WriteAsync(context, HtmlType, "<p>back</p>"u8.ToArray()));

        var page = Success(await FetchAsync("/page"));

        Assert.Equal("back", page.Document.DocumentNode.InnerText);
    }

    [Theory]
    [InlineData("3600")]
    [InlineData("Fri, 31 Dec 2100 23:59:59 GMT")]
    public async Task FetchAsync_WhenAskedToWaitLong_GivesUpAtOnce(string retryAfter)
    {
        _site.Map("/page", context =>
        {
            context.Response.Headers.RetryAfter = retryAfter;
            return WriteStatusAsync(context, 503);
        });

        var failure = Failure(await FetchAsync("/page"));

        Assert.Equal(PageError.HttpStatus, failure.Error);
        Assert.Single(_site.RequestedPaths);
    }

    [Fact]
    public async Task FetchAsync_WhenNobodyListens_Fails()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var failure = Failure(await FetchAsync(new Uri($"http://127.0.0.1:{port}/"), TestHost.FastLimits with { MaxRetries = 1 }));

        Assert.Equal(PageError.RequestFailed, failure.Error);
    }

    [Fact]
    public async Task FetchAsync_WhenTheServerDoesNotAnswer_TimesOut()
    {
        _site.Map("/page", context => Task.Delay(Timeout.Infinite, context.RequestAborted));

        var failure = Failure(await FetchAsync("/page", _shortTimeouts));

        Assert.Equal(PageError.RequestFailed, failure.Error);
        Assert.Contains("timed out", failure.Message);
        Assert.Equal(2, _site.RequestedPaths.Count);
    }

    [Fact]
    public async Task FetchAsync_WhenTheBodyStalls_TimesOut()
    {
        _site.Map("/page", async context =>
        {
            await WriteAsync(context, HtmlType, "<p>half"u8.ToArray());
            await context.Response.Body.FlushAsync(context.RequestAborted);
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });

        var failure = Failure(await FetchAsync("/page", _shortTimeouts));

        Assert.Equal(PageError.RequestFailed, failure.Error);
        Assert.Contains("timed out", failure.Message);
    }

    [Fact]
    public async Task FetchAsync_WhenTheConnectionBreaks_Fails()
    {
        _site.Map("/page", async context =>
        {
            context.Response.ContentLength = 1000;
            await WriteAsync(context, HtmlType, "<p>half"u8.ToArray());
            await context.Response.Body.FlushAsync(context.RequestAborted);
            // Let the headers arrive first: a failure before them is retried, one in the body is not.
            await Task.Delay(TimeSpan.FromMilliseconds(200), context.RequestAborted);
            context.Abort();
        });

        var failure = Failure(await FetchAsync("/page"));

        Assert.Equal(PageError.RequestFailed, failure.Error);
    }

    [Theory]
    [InlineData("gzip")]
    [InlineData("br")]
    [InlineData("deflate")]
    public async Task FetchAsync_WithBrokenCompression_Fails(string encoding)
    {
        _site.Map("/page", context =>
        {
            context.Response.Headers.ContentEncoding = encoding;
            return WriteAsync(context, HtmlType, "<p>not gzip at all</p>"u8.ToArray());
        });

        var failure = Failure(await FetchAsync("/page"));

        Assert.Equal(PageError.RequestFailed, failure.Error);
    }

    [Fact]
    public async Task FetchAsync_WhenCancelled_Throws()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        _site.Map("/page", async context =>
        {
            await cancellation.CancelAsync();
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });
        using var host = TestHost.Create();
        var fetcher = host.Services.GetRequiredService<PageFetcher>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => fetcher.FetchAsync(new Uri(_site.BaseUri, "/page"), cancellation.Token));
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("image/png")]
    [InlineData("text/plain")]
    [InlineData("application/json")]
    public async Task FetchAsync_WhenTheResponseIsNotHtml_RejectsIt(string contentType)
    {
        _site.MapBytes("/file", contentType, [1, 2, 3]);

        var failure = Failure(await FetchAsync("/file"));

        Assert.Equal(PageError.Rejected, failure.Error);
        Assert.Contains(contentType, failure.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FetchAsync_WithTooLargePage_RejectsIt(bool declaresLength)
    {
        var body = new byte[1001];
        _site.Map("/page", context =>
        {
            context.Response.ContentLength = declaresLength ? body.Length : null;
            return WriteAsync(context, HtmlType, body);
        });

        var failure = Failure(await FetchAsync("/page", TestHost.FastLimits with { MaxPageBytes = 1000 }));

        Assert.Equal(PageError.Rejected, failure.Error);
    }

    [Fact]
    public async Task FetchAsync_WhenTheUnpackedPageIsTooLarge_RejectsIt()
    {
        _site.Map("/bomb", context =>
        {
            context.Response.Headers.ContentEncoding = "gzip";
            return WriteAsync(context, HtmlType, Compress("gzip", new byte[1_000_000]));
        });

        var failure = Failure(await FetchAsync("/bomb", TestHost.FastLimits with { MaxPageBytes = 100_000 }));

        Assert.Equal(PageError.Rejected, failure.Error);
    }

    // Without a limit the parser works on this page for minutes.
    [Fact]
    public async Task FetchAsync_WithExtremeNesting_RejectsItQuickly()
    {
        _site.MapBytes("/deep", HtmlType, Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("<div>", 100_000))));

        var failure = Failure(await FetchAsync("/deep").WaitAsync(TimeSpan.FromSeconds(10), Ct));

        Assert.Equal(PageError.Rejected, failure.Error);
    }

    [Fact]
    public async Task FetchAsync_WithManyUnclosedListItems_AcceptsThePage()
    {
        _site.MapBytes("/list", HtmlType, Encoding.ASCII.GetBytes("<ul>" + string.Concat(Enumerable.Repeat("<li>x", 5000))));

        var page = Success(await FetchAsync("/list"));

        Assert.Equal(5000, page.Document.DocumentNode.Descendants("li").Count());
    }

    [Fact]
    public async Task FetchAsync_WhenParsingTakesTooLong_RejectsThePage()
    {
        _site.MapBytes("/list", HtmlType, SlowToParse());

        var failure = Failure(await FetchAsync("/list", TestHost.FastLimits with { ParseTimeout = TimeSpan.FromMilliseconds(1) }));

        Assert.Equal(PageError.Rejected, failure.Error);
        Assert.Contains("parse", failure.Message);
    }

    [Fact]
    public async Task FetchAsync_WhenCancelledDuringParsing_StopsAtOnce()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        _site.Map("/list", async context =>
        {
            // Shortly after the page has arrived, and long before it is parsed.
            context.Response.OnCompleted(() =>
            {
                cancellation.CancelAfter(TimeSpan.FromMilliseconds(20));
                return Task.CompletedTask;
            });
            await WriteAsync(context, HtmlType, SlowToParse());
        });
        using var host = TestHost.Create();
        var fetcher = host.Services.GetRequiredService<PageFetcher>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => fetcher.FetchAsync(new Uri(_site.BaseUri, "/list"), cancellation.Token));
    }

    // Takes the parser half a second on a fast computer and several seconds on a slow one.
    private static byte[] SlowToParse() =>
        Encoding.ASCII.GetBytes("<ul>" + string.Concat(Enumerable.Repeat("<li><a href=x>x</a>", 15_000)));

    private Task<PageResult> FetchAsync(string path, ScraperLimits? limits = null) =>
        FetchAsync(new Uri(_site.BaseUri, path), limits);

    private static async Task<PageResult> FetchAsync(Uri url, ScraperLimits? limits = null)
    {
        using var host = TestHost.Create(limits);
        return await host.Services.GetRequiredService<PageFetcher>().FetchAsync(url, Ct);
    }

    private static PageResult.Success Success(PageResult result) => Assert.IsType<PageResult.Success>(result);

    private static PageResult.Failure Failure(PageResult result) => Assert.IsType<PageResult.Failure>(result);

    private static async Task WriteAsync(HttpContext context, string? contentType, byte[] body)
    {
        context.Response.ContentType = contentType;
        await context.Response.Body.WriteAsync(body, context.RequestAborted);
    }

    private static Task WriteStatusAsync(HttpContext context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    private static byte[] Compress(string encoding, byte[] content)
    {
        using var packed = new MemoryStream();
        using (Stream stream = encoding switch
        {
            "gzip" => new GZipStream(packed, CompressionLevel.Fastest),
            "br" => new BrotliStream(packed, CompressionLevel.Fastest),
            _ => new ZLibStream(packed, CompressionLevel.Fastest)
        })
        {
            stream.Write(content);
        }

        return packed.ToArray();
    }
}
