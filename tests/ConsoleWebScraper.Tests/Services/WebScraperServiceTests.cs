using ConsoleWebScraper.Logging;
using ConsoleWebScraper.Services;
using ConsoleWebScraper.Tests.Infrastructure;

namespace ConsoleWebScraper.Tests.Services;

/// <summary>
/// Behaviour that must survive the rewrite. The static logger allows only one test at a time,
/// so these tests stay in one class: xUnit runs the tests of a class sequentially.
/// </summary>
public sealed class WebScraperServiceTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly WebScraperService _service = new();

    public WebScraperServiceTests() => Logger.Initialize(_folder.FullPath);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task SaveUrlsToDoc_WithRepeatedAbsoluteUrls_WritesEachOnceInPageOrder()
    {
        var file = _folder.Combine("List.txt");
        List<string> urls = ["https://example.com/b", "http://example.com/a", "https://example.com/b"];

        await _service.SaveUrlsToDoc(file, urls);

        Assert.Equal(["https://example.com/b", "http://example.com/a"], await File.ReadAllLinesAsync(file, Ct));
    }

    [Fact]
    public async Task SaveContentToDoc_WithScriptStyleAndComment_WritesOnlyVisibleText()
    {
        var file = _folder.Combine("Content.txt");
        const string html = """
            <html><head><style>p { color: red }</style></head>
            <body><h1>Title</h1><!-- hidden --><script>alert("x")</script><p>Body text</p></body></html>
            """;

        await _service.SaveContentToDoc(file, html);

        Assert.Equal(["Title", "Body text"], await File.ReadAllLinesAsync(file, Ct));
    }

    [Fact]
    public async Task SaveContentToDoc_WithLineBreaksAndRepeatedSpaces_CollapsesWhitespace()
    {
        var file = _folder.Combine("Content.txt");

        await _service.SaveContentToDoc(file, "<p>one\r\n   two\t\tthree&nbsp;four</p>");

        Assert.Equal(["one two three four"], await File.ReadAllLinesAsync(file, Ct));
    }

    [Fact]
    public async Task SaveContentToDoc_WithoutText_WritesAnEmptyFile()
    {
        var file = _folder.Combine("Content.txt");

        await _service.SaveContentToDoc(file, "<table><tr><td>&nbsp;</td></tr></table>");

        Assert.Empty(await File.ReadAllLinesAsync(file, Ct));
    }

    [Fact]
    public async Task SaveImagesToDoc_WithRelativeSource_SavesTheImageBytes()
    {
        byte[] image = [0x89, 0x50, 0x4E, 0x47, 0x00, 0xFF];
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/blog/img/logo.png", "image/png", image);

        await _service.SaveImagesToDoc(_folder.FullPath, """<img src="img/logo.png">""", $"{site.BaseUri}blog/post");

        Assert.Equal(image, await File.ReadAllBytesAsync(_folder.Combine("logo.png"), Ct));
    }

    [Fact]
    public async Task SaveImagesToDoc_WhenOneImageIsMissing_SavesTheOthers()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/first.png", "image/png", [1]);
        site.MapBytes("/last.png", "image/png", [2]);
        const string html = """<img src="/first.png"><img src="/missing.png"><img src="/last.png">""";

        await _service.SaveImagesToDoc(_folder.FullPath, html, site.BaseUri.ToString());

        Assert.Contains("/missing.png", site.RequestedPaths);
        Assert.Equal(["first.png", "last.png"], SavedImages());
    }

    [Fact]
    public async Task SaveImagesToDoc_WithoutImages_SendsNoRequests()
    {
        await using var site = await TestSite.StartAsync(Ct);

        await _service.SaveImagesToDoc(_folder.FullPath, "<p>No images</p>", site.BaseUri.ToString());

        Assert.Empty(site.RequestedPaths);
        Assert.Empty(SavedImages());
    }

    [Fact]
    public async Task SaveImagesToDoc_WithManyImages_DownloadsAtMostFiveAtOnce()
    {
        const int imageCount = 20;
        var active = 0;
        var peak = 0;
        var gate = new Lock();
        await using var site = await TestSite.StartAsync(Ct);
        foreach (var number in Enumerable.Range(1, imageCount))
        {
            site.Map($"/{number}.png", async context =>
            {
                lock (gate)
                {
                    peak = Math.Max(peak, ++active);
                }

                await Task.Delay(TimeSpan.FromMilliseconds(50), context.RequestAborted);
                lock (gate)
                {
                    active--;
                }

                context.Response.ContentType = "image/png";
                await context.Response.Body.WriteAsync(new byte[] { 1 }, context.RequestAborted);
            });
        }

        var html = string.Concat(Enumerable.Range(1, imageCount).Select(number => $"""<img src="/{number}.png">"""));

        await _service.SaveImagesToDoc(_folder.FullPath, html, site.BaseUri.ToString());

        Assert.Equal(imageCount, SavedImages().Length);
        Assert.InRange(peak, 2, 5);
    }

    private string[] SavedImages() =>
        [.. Directory.EnumerateFiles(_folder.FullPath, "*.png").Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];
}
