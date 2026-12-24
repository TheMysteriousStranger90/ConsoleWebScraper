using System.CommandLine;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using ConsoleWebScraper.Services;
using ConsoleWebScraper.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace ConsoleWebScraper.Tests.Commands;

/// <summary>Runs the whole app in-process: arguments in, exit code, output and files out.</summary>
public sealed class ScrapeCommandTests : IAsyncLifetime
{
    private const string Html = """
        <title>Shop</title><a href="/cart">Cart</a><img src="/logo.png"><img src="/missing.png">
        """;

    private readonly TempFolder _folder = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private TimeProvider _clock = TimeProvider.System;
    private TestSite _site = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string PageUrl => new Uri(_site.BaseUri, "/page").AbsoluteUri;

    private string Target => _folder.Combine("result");

    private string DefaultRoot => _folder.Combine("default");

    public async ValueTask InitializeAsync()
    {
        _site = await TestSite.StartAsync(Ct);
        _site.MapBytes("/page", "text/html", System.Text.Encoding.UTF8.GetBytes(Html));
        _site.MapBytes("/logo.png", "image/png", [1, 2, 3]);
    }

    public async ValueTask DisposeAsync()
    {
        await _site.DisposeAsync();
        _folder.Dispose();
    }

    [Fact]
    public async Task Scrape_WithOutputFolder_SavesEverythingThere()
    {
        var exitCode = await RunAsync("scrape", PageUrl, "--output", Target);

        Assert.Equal(0, exitCode);
        Assert.Equal(["Content.txt", "Images", "List.txt", "result.json", "scraper.log"], Entries(Target));
        Assert.Equal([new Uri(_site.BaseUri, "/cart").AbsoluteUri], await File.ReadAllLinesAsync(Path.Combine(Target, "List.txt"), Ct));
        Assert.Equal(["Shop", "Cart"], await File.ReadAllLinesAsync(Path.Combine(Target, "Content.txt"), Ct));
        Assert.Equal(["logo.png"], Entries(Path.Combine(Target, "Images")));
    }

    [Fact]
    public async Task Scrape_WhenSaved_PrintsOnlyTheFolder()
    {
        await RunAsync("scrape", PageUrl, "-o", Target);

        Assert.Equal(Target + Environment.NewLine, _output.ToString());
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public async Task Scrape_WhenSaved_LogsTheWholeRunToTheFile()
    {
        await RunAsync("scrape", PageUrl, "-o", Target);

        var log = await File.ReadAllLinesAsync(Path.Combine(Target, "scraper.log"), Ct);
        Assert.Contains($"[Information] Scraping {PageUrl}", log[0]);
        Assert.Contains(log, line => line.Contains("[Warning] Skipped") && line.EndsWith("missing.png: status 404"));
        Assert.EndsWith("[Information] Saved 1 of 2 images", log[^1]);
    }

    [Fact]
    public async Task Scrape_WithoutOutput_CreatesAFolderNamedByLocalTime()
    {
        // Only here: retries wait on the same clock, and this one stands still.
        _clock = new FakeTimeProvider(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero));

        await RunAsync("scrape", PageUrl);
        await RunAsync("scrape", PageUrl);

        Assert.Equal(["20260304050607", "20260304050607-2"], Entries(DefaultRoot));
        Assert.Equal(["Content.txt", "Images", "List.txt", "result.json", "scraper.log"], Entries(Path.Combine(DefaultRoot, "20260304050607-2")));
    }

    [Fact]
    public async Task Scrape_WithMarkdownFormat_SavesContentMdInsteadOfContentTxt()
    {
        _site.MapBytes("/page", "text/html", "<h1>Shop</h1><ul><li>Cart</li></ul>"u8.ToArray());

        var exitCode = await RunAsync("scrape", PageUrl, "-o", Target, "--format", "markdown");

        Assert.Equal(0, exitCode);
        Assert.Equal(["Content.md", "Images", "List.txt", "result.json", "scraper.log"], Entries(Target));
        Assert.Equal("# Shop\n\n- Cart\n", await File.ReadAllTextAsync(Path.Combine(Target, "Content.md"), Ct));
    }

    [Theory]
    [InlineData("links", "List.txt")]
    [InlineData("text", "Content.txt")]
    [InlineData("images", "Images")]
    [InlineData("links,text", "Content.txt", "List.txt")]
    [InlineData("Text, LINKS,text", "Content.txt", "List.txt")]
    [InlineData("links,text,images", "Content.txt", "Images", "List.txt")]
    public async Task Scrape_WithOnly_SavesOnlyTheChosenParts(string only, params string[] expected)
    {
        var exitCode = await RunAsync("scrape", PageUrl, "-o", Target, "--only", only);

        Assert.Equal(0, exitCode);
        Assert.Equal([.. expected, "result.json", "scraper.log"], Entries(Target));
    }

    [Fact]
    public async Task Scrape_WhenSaved_DescribesTheResultInJson()
    {
        _site.Map("/old", context =>
        {
            context.Response.Redirect("/page");
            return Task.CompletedTask;
        });
        _site.MapBytes("/page", "text/html", """
            <title>Shop &amp; Co</title>
            <a href="/cart"><img src="/b/logo.png"></a><a href="/cart">Кошик <b>(2)</b></a><a href="/help">Help</a>
            <img src="/logo.png"><img src="/missing.png">
            """u8.ToArray());
        _site.MapBytes("/b/logo.png", "image/png", [4]);
        var site = _site.BaseUri.AbsoluteUri;

        await RunAsync("scrape", $"{site}old", "-o", Target);

        var expected = $$"""
            {
              "url": "{{site}}old",
              "finalUrl": "{{site}}page",
              "title": "Shop & Co",
              "links": [
                { "url": "{{site}}cart", "text": "Кошик (2)" },
                { "url": "{{site}}help", "text": "Help" }
              ],
              "images": [
                { "url": "{{site}}b/logo.png", "file": "Images/logo.png" },
                { "url": "{{site}}logo.png", "file": "Images/logo-2.png" },
                { "url": "{{site}}missing.png", "file": null, "error": "status 404" }
              ]
            }
            """;
        var json = await File.ReadAllTextAsync(Path.Combine(Target, "result.json"), Ct);
        Assert.Equal(JsonNode.Parse(expected)!.ToJsonString(), JsonNode.Parse(json)!.ToJsonString());
        Assert.Contains("Кошик", json);
        Assert.Contains("Shop & Co", json);
    }

    [Fact]
    public async Task Scrape_WithOnlyText_LeavesLinksAndImagesOutOfTheJson()
    {
        await RunAsync("scrape", PageUrl, "-o", Target, "--only", "text");

        var json = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(Target, "result.json"), Ct))!.AsObject();
        Assert.Equal(["url", "finalUrl", "title"], json.Select(property => property.Key));
    }

    [Fact]
    public async Task Scrape_WithoutImagesInOnly_RequestsNoImages()
    {
        await RunAsync("scrape", PageUrl, "-o", Target, "--only", "links,text");

        Assert.Equal(["/page"], _site.RequestedPaths);
        Assert.DoesNotContain("images", await File.ReadAllTextAsync(Path.Combine(Target, "scraper.log"), Ct));
    }

    [Fact]
    public async Task Scrape_WithExistingEmptyFolder_UsesIt()
    {
        Directory.CreateDirectory(Target);

        var exitCode = await RunAsync("scrape", PageUrl, "-o", Target);

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Scrape_WithFolderInUse_FailsBeforeAnyRequest()
    {
        await FillTargetAsync();

        var exitCode = await RunAsync("scrape", PageUrl, "-o", Target);

        Assert.Equal(3, exitCode);
        Assert.Empty(_site.RequestedPaths);
        Assert.Empty(_output.ToString());
        Assert.Equal(["List.txt", "notes.txt"], Entries(Target));
    }

    [Fact]
    public async Task Scrape_WithForce_OverwritesItsFilesAndKeepsOthers()
    {
        await FillTargetAsync();

        var exitCode = await RunAsync("scrape", PageUrl, "-o", Target, "--force");

        Assert.Equal(0, exitCode);
        Assert.Equal("mine", await File.ReadAllTextAsync(Path.Combine(Target, "notes.txt"), Ct));
        Assert.DoesNotContain("old", await File.ReadAllTextAsync(Path.Combine(Target, "List.txt"), Ct));
    }

    [Fact]
    public async Task Scrape_WithForceTwice_KeepsOnlyTheLastLog()
    {
        await RunAsync("scrape", PageUrl, "-o", Target);

        await RunAsync("scrape", PageUrl, "-o", Target, "--force");

        var log = await File.ReadAllLinesAsync(Path.Combine(Target, "scraper.log"), Ct);
        Assert.Single(log, line => line.Contains("Scraping"));
        Assert.Equal(["logo.png"], Entries(Path.Combine(Target, "Images")));
    }

    [Fact]
    public async Task Scrape_WhenTheOutputIsAFile_ReturnsOutputUnavailable()
    {
        await File.WriteAllTextAsync(Target, "a file", Ct);

        var exitCode = await RunAsync("scrape", PageUrl, "-o", Target);

        Assert.Equal(3, exitCode);
        Assert.Equal("a file", await File.ReadAllTextAsync(Target, Ct));
    }

    [Theory]
    [InlineData("example.com")]
    [InlineData("ftp://example.com/")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("")]
    public async Task Scrape_WithInvalidUrl_ReturnsInvalidUrl(string url)
    {
        var exitCode = await RunAsync("scrape", url, "-o", Target);

        Assert.Equal(2, exitCode);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Scrape_WhenNobodyListens_ReturnsRequestFailed()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var exitCode = await RunAsync("scrape", $"http://127.0.0.1:{port}/", "-o", Target);

        Assert.Equal(4, exitCode);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Scrape_WithMissingPage_ReturnsHttpError()
    {
        var exitCode = await RunAsync("scrape", new Uri(_site.BaseUri, "/none").AbsoluteUri, "-o", Target);

        Assert.Equal(5, exitCode);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Scrape_WhenTheAnswerIsNotHtml_ReturnsPageRejected()
    {
        var exitCode = await RunAsync("scrape", new Uri(_site.BaseUri, "/logo.png").AbsoluteUri, "-o", Target);

        Assert.Equal(6, exitCode);
        AssertNothingSaved();
    }

    [Fact]
    public async Task Scrape_WhenCancelledDuringImages_ReturnsCancelledWithoutPartialFiles()
    {
        // A result of an earlier scrape must not look like the result of this one.
        Directory.CreateDirectory(Target);
        await File.WriteAllTextAsync(Path.Combine(Target, "result.json"), "{}", Ct);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        _site.Map("/logo.png", async context =>
        {
            context.Response.ContentType = "image/png";
            await context.Response.Body.WriteAsync(new byte[10], context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(200));
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });

        var exitCode = await RunUntilCancelledAsync(["scrape", PageUrl, "-o", Target, "--force"], cancellation.Token);

        Assert.Equal(130, exitCode);
        Assert.Empty(_output.ToString());
        Assert.Empty(Entries(Path.Combine(Target, "Images")));
        Assert.DoesNotContain("result.json", Entries(Target));
    }

    [Theory]
    [InlineData]
    [InlineData("scrape")]
    [InlineData("scrape", "http://a.test/", "http://b.test/")]
    [InlineData("scrape", "http://a.test/", "--output")]
    [InlineData("scrape", "http://a.test/", "--output", " ")]
    [InlineData("scrape", "http://a.test/", "--unknown")]
    [InlineData("scrape", "http://a.test/", "--format", "pdf")]
    [InlineData("scrape", "http://a.test/", "--only")]
    [InlineData("scrape", "http://a.test/", "--only", "links,videos")]
    [InlineData("scrape", "http://a.test/", "--only", " , ")]
    [InlineData("scrape", "http://a.test/", "--only", "7")]
    [InlineData("download", "http://a.test/")]
    public async Task Run_WithWrongArguments_ReturnsFailureAndExplainsOnStandardError(params string[] args)
    {
        var exitCode = await RunAsync(args);

        Assert.Equal(1, exitCode);
        Assert.Empty(_output.ToString());
        Assert.Contains("--help", _error.ToString());
        Assert.Empty(_site.RequestedPaths);
    }

    [Fact]
    public async Task Run_WithHelp_ListsOptionsAndExitCodes()
    {
        var exitCode = await RunAsync("scrape", "--help");

        Assert.Equal(0, exitCode);
        Assert.All(["<url>", "--output", "--force", "--format", "--only", "Exit codes:", "130"], text => Assert.Contains(text, _output.ToString()));
    }

    [Fact]
    public async Task Run_WithVersion_PrintsTheAppVersion()
    {
        var exitCode = await RunAsync("--version");

        Assert.Equal(0, exitCode);
        Assert.StartsWith(AppVersion.Current, _output.ToString());
    }

    private Task<int> RunAsync(params string[] args) => RunUntilCancelledAsync(args, Ct);

    private Task<int> RunUntilCancelledAsync(string[] args, CancellationToken ct) =>
        Cli.RunAsync(
            args,
            new InvocationConfiguration { Output = _output, Error = _error },
            services =>
            {
                TestHost.Configure(services, TestHost.FastLimits with { MaxRetries = 1 });
                services.AddSingleton(_clock);
                services.AddSingleton(new OutputSettings(DefaultRoot));
            },
            ct);

    private async Task FillTargetAsync()
    {
        Directory.CreateDirectory(Target);
        await File.WriteAllTextAsync(Path.Combine(Target, "notes.txt"), "mine", Ct);
        await File.WriteAllTextAsync(Path.Combine(Target, "List.txt"), "old", Ct);
    }

    private void AssertNothingSaved()
    {
        Assert.Empty(_output.ToString());
        Assert.False(Directory.Exists(Target));
    }

    private static string[] Entries(string folder) =>
    [
        .. Directory.EnumerateFileSystemEntries(folder)
            .Select(entry => Path.GetFileName(entry))
            // Antivirus software can put its own short-lived .tmp copies next to a new file.
            .Where(name => !name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal)
    ];
}
