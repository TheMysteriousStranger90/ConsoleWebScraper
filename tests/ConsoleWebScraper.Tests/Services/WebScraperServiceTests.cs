using ConsoleWebScraper.Logging;
using ConsoleWebScraper.Services;
using ConsoleWebScraper.Tests.Infrastructure;
using HtmlAgilityPack;
using Microsoft.AspNetCore.Http;

namespace ConsoleWebScraper.Tests.Services;

/// <summary>
/// Behaviour that must survive the rewrite. The static logger allows only one test at a time,
/// so these tests stay in one class: xUnit runs the tests of a class sequentially.
/// </summary>
public sealed class WebScraperServiceTests : IDisposable
{
    private const int ImageSizeLimit = 50 * 1024 * 1024;

    private readonly TempFolder _folder = new();
    private readonly WebScraperService _service = new();

    public WebScraperServiceTests()
    {
        Logger.Initialize(_folder.FullPath);
        Directory.CreateDirectory(ImagesFolder);
    }

    private string ImagesFolder => _folder.Combine("Images");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task SaveUrlsToDoc_WithLinks_WritesOneAddressPerLine()
    {
        var file = _folder.Combine("List.txt");
        List<Uri> links = [new("https://example.com/b"), new("http://example.com/a?x=1&y=2#z")];

        await _service.SaveUrlsToDoc(file, links);

        Assert.Equal(["https://example.com/b", "http://example.com/a?x=1&y=2#z"], await File.ReadAllLinesAsync(file, Ct));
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

        await SaveImagesAsync("""<img src="img/logo.png">""", new Uri(site.BaseUri, "/blog/post"));

        Assert.Equal(image, await File.ReadAllBytesAsync(Path.Combine(ImagesFolder, "logo.png"), Ct));
    }

    [Fact]
    public async Task SaveImagesToDoc_WhenOneImageIsMissing_SavesTheOthers()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/first.png", "image/png", [1]);
        site.MapBytes("/last.png", "image/png", [2]);
        const string html = """<img src="/first.png"><img src="/missing.png"><img src="/last.png">""";

        await SaveImagesAsync(html, site.BaseUri);

        Assert.Contains("/missing.png", site.RequestedPaths);
        Assert.Equal(["first.png", "last.png"], SavedImages());
    }

    [Fact]
    public async Task SaveImagesToDoc_WithoutImages_SendsNoRequests()
    {
        await using var site = await TestSite.StartAsync(Ct);

        await SaveImagesAsync("<p>No images</p>", site.BaseUri);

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

        await SaveImagesAsync(html, site.BaseUri);

        Assert.Equal(imageCount, SavedImages().Length);
        Assert.InRange(peak, 2, 5);
    }

    [Fact]
    public async Task SaveImagesToDoc_WithSameNameInDifferentFolders_KeepsBoth()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/a/logo.png", "image/png", [1]);
        site.MapBytes("/b/logo.png", "image/png", [2]);

        await SaveImagesAsync("""<img src="/a/logo.png"><img src="/b/logo.png">""", site.BaseUri);

        Assert.Equal(["logo-2.png", "logo.png"], SavedImages());
        Assert.Equal([1], await File.ReadAllBytesAsync(Path.Combine(ImagesFolder, "logo.png"), Ct));
        Assert.Equal([2], await File.ReadAllBytesAsync(Path.Combine(ImagesFolder, "logo-2.png"), Ct));
    }

    [Fact]
    public async Task SaveImagesToDoc_WithRepeatedImage_DownloadsItOnce()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/logo.png", "image/png", [1]);

        await SaveImagesAsync("""<img src="/logo.png"><img src="logo.png"><img src="/logo.png">""", site.BaseUri);

        Assert.Equal(["/logo.png"], site.RequestedPaths);
        Assert.Equal(["logo.png"], SavedImages());
    }

    [Fact]
    public async Task SaveImagesToDoc_WithEntityInAddress_RequestsTheDecodedAddress()
    {
        string? query = null;
        await using var site = await TestSite.StartAsync(Ct);
        site.Map("/chart.png", async context =>
        {
            query = context.Request.QueryString.Value;
            context.Response.ContentType = "image/png";
            await context.Response.Body.WriteAsync(new byte[] { 1 }, context.RequestAborted);
        });

        await SaveImagesAsync("""<img src="/chart.png?w=1&amp;h=2">""", site.BaseUri);

        Assert.Equal("?w=1&h=2", query);
    }

    [Fact]
    public async Task SaveImagesToDoc_WithBaseElement_ResolvesAgainstIt()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/static/logo.png", "image/png", [1]);

        await SaveImagesAsync("""<base href="/static/"><img src="logo.png">""", site.BaseUri);

        Assert.Equal(["logo.png"], SavedImages());
    }

    [Theory]
    [InlineData("/photo", "image/jpeg", "photo.jpg")]
    [InlineData("/image.php", "image/png", "image.php.png")]
    [InlineData("/avatars/", "image/webp; q=1", "image.webp")]
    [InlineData("/icon", "image/svg+xml", "icon.svg")]
    [InlineData("/logo.png", "application/octet-stream", "logo.png")]
    [InlineData("/logo.png", "binary/octet-stream", "logo.png")]
    [InlineData("/photo.jpg", "application/jpg", "photo.jpg")]
    public async Task SaveImagesToDoc_WithImageResponse_NamesTheFileByAddressAndType(string path, string contentType, string expected)
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes(path, contentType, [1]);

        await SaveImagesAsync($"""<img src="{path}">""", site.BaseUri);

        Assert.Equal([expected], SavedImages());
    }

    [Theory]
    [InlineData("/login.png", "text/html")]
    [InlineData("/data.png", "application/json")]
    [InlineData("/page.png", "application/xhtml+xml")]
    [InlineData("/file", "application/octet-stream")]
    public async Task SaveImagesToDoc_WhenTheResponseIsNotAnImage_SavesNothing(string path, string contentType)
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes(path, contentType, "<html></html>"u8.ToArray());

        await SaveImagesAsync($"""<img src="{path}">""", site.BaseUri);

        Assert.Equal([path], site.RequestedPaths);
        Assert.Empty(SavedImages());
    }

    [Fact]
    public async Task SaveImagesToDoc_WhenTheConnectionBreaks_LeavesNoPartialFile()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.Map("/broken.png", async context =>
        {
            context.Response.ContentType = "image/png";
            context.Response.ContentLength = 1000;
            await context.Response.Body.WriteAsync(new byte[10], context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            context.Abort();
        });

        await SaveImagesAsync("""<img src="/broken.png">""", site.BaseUri);

        Assert.Equal(["/broken.png"], site.RequestedPaths);
        Assert.Empty(SavedImages());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveImagesToDoc_WithTooLargeImage_LeavesNoFile(bool declaresLength)
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.Map("/huge.png", async context =>
        {
            context.Response.ContentType = "image/png";
            context.Response.ContentLength = declaresLength ? ImageSizeLimit + 1 : null;
            var chunk = new byte[1024 * 1024];
            for (var sent = 0; sent < ImageSizeLimit; sent += chunk.Length)
            {
                await context.Response.Body.WriteAsync(chunk, context.RequestAborted);
            }

            await context.Response.Body.WriteAsync(new byte[1], context.RequestAborted);
        });

        await SaveImagesAsync("""<img src="/huge.png">""", site.BaseUri);

        Assert.Equal(["/huge.png"], site.RequestedPaths);
        Assert.Empty(SavedImages());
    }

    [Theory]
    [InlineData("/..%5C..%5Cescape.png", "escape.png")]
    [InlineData("/..%2F..%2Fescape.png", "escape.png")]
    [InlineData("/a%3Ab.png", "a_b.png")]
    [InlineData("/CON.png", "_CON.png")]
    public async Task SaveImagesToDoc_WithDangerousName_SavesASafeNameInsideTheFolder(string address, string expected)
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapAll(async context =>
        {
            context.Response.ContentType = "image/png";
            await context.Response.Body.WriteAsync(new byte[] { 1 }, context.RequestAborted);
        });

        await SaveImagesAsync($"""<img src="{address}">""", site.BaseUri);

        Assert.Equal([expected], SavedImages());
        Assert.Equal(["scraper.log"], Directory.EnumerateFiles(_folder.FullPath).Select(Path.GetFileName));
        Assert.Equal([1], await File.ReadAllBytesAsync(Path.Combine(ImagesFolder, expected), Ct));
    }

    private Task SaveImagesAsync(string html, Uri pageUri)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return _service.SaveImagesToDoc(ImagesFolder, ImageExtractor.Extract(document, DocumentBase.Resolve(document, pageUri)));
    }

    private string[] SavedImages() =>
    [
        .. Directory.EnumerateFiles(ImagesFolder)
            .Select(file => Path.GetFileName(file))
            // Antivirus software can put its own short-lived .tmp copies next to a new file.
            .Where(name => !name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal)
    ];
}
