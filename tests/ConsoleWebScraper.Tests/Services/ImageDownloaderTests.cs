using ConsoleWebScraper.Services;
using ConsoleWebScraper.Tests.Infrastructure;
using HtmlAgilityPack;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace ConsoleWebScraper.Tests.Services;

public sealed class ImageDownloaderTests : IDisposable
{
    private const int ImageSizeLimit = 1000;

    private readonly TempFolder _folder = new();

    public ImageDownloaderTests() => Directory.CreateDirectory(ImagesFolder);

    private string ImagesFolder => _folder.Combine("Images");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task DownloadAllAsync_WithRelativeSource_SavesTheImageBytes()
    {
        byte[] image = [0x89, 0x50, 0x4E, 0x47, 0x00, 0xFF];
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/blog/img/logo.png", "image/png", image);

        await SaveImagesAsync("""<img src="img/logo.png">""", new Uri(site.BaseUri, "/blog/post"));

        Assert.Equal(image, await File.ReadAllBytesAsync(Path.Combine(ImagesFolder, "logo.png"), Ct));
    }

    [Fact]
    public async Task DownloadAllAsync_WhenOneImageIsMissing_SavesTheOthers()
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
    public async Task DownloadAllAsync_WithoutImages_SendsNoRequests()
    {
        await using var site = await TestSite.StartAsync(Ct);

        await SaveImagesAsync("<p>No images</p>", site.BaseUri);

        Assert.Empty(site.RequestedPaths);
        Assert.Empty(SavedImages());
    }

    [Fact]
    public async Task DownloadAllAsync_WithManyImages_DownloadsAtMostFiveAtOnce()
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
    public async Task DownloadAllAsync_WithSameNameInDifferentFolders_KeepsBoth()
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
    public async Task DownloadAllAsync_WithRepeatedImage_DownloadsItOnce()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/logo.png", "image/png", [1]);

        await SaveImagesAsync("""<img src="/logo.png"><img src="logo.png"><img src="/logo.png">""", site.BaseUri);

        Assert.Equal(["/logo.png"], site.RequestedPaths);
        Assert.Equal(["logo.png"], SavedImages());
    }

    [Fact]
    public async Task DownloadAllAsync_WithEntityInAddress_RequestsTheDecodedAddress()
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
    public async Task DownloadAllAsync_WithBaseElement_ResolvesAgainstIt()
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
    public async Task DownloadAllAsync_WithImageResponse_NamesTheFileByAddressAndType(string path, string contentType, string expected)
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
    public async Task DownloadAllAsync_WhenTheResponseIsNotAnImage_SavesNothing(string path, string contentType)
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes(path, contentType, "<html></html>"u8.ToArray());

        await SaveImagesAsync($"""<img src="{path}">""", site.BaseUri);

        Assert.Equal([path], site.RequestedPaths);
        Assert.Empty(SavedImages());
    }

    [Fact]
    public async Task DownloadAllAsync_WhenTheConnectionBreaks_LeavesNoPartialFile()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.Map("/broken.png", async context =>
        {
            context.Response.ContentType = "image/png";
            context.Response.ContentLength = 1000;
            await context.Response.Body.WriteAsync(new byte[10], context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            // Let the headers arrive first: a failure before them is retried, one in the body is not.
            await Task.Delay(TimeSpan.FromMilliseconds(200), context.RequestAborted);
            context.Abort();
        });

        await SaveImagesAsync("""<img src="/broken.png">""", site.BaseUri);

        Assert.Equal(["/broken.png"], site.RequestedPaths);
        Assert.Empty(SavedImages());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DownloadAllAsync_WithTooLargeImage_LeavesNoFile(bool declaresLength)
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.Map("/huge.png", async context =>
        {
            context.Response.ContentType = "image/png";
            context.Response.ContentLength = declaresLength ? ImageSizeLimit + 1 : null;
            await context.Response.Body.WriteAsync(new byte[ImageSizeLimit + 1], context.RequestAborted);
        });

        await SaveImagesAsync(
            """<img src="/huge.png">""", site.BaseUri, TestHost.FastLimits with { MaxImageBytes = ImageSizeLimit });

        Assert.Equal(["/huge.png"], site.RequestedPaths);
        Assert.Empty(SavedImages());
    }

    [Theory]
    [InlineData("/..%5C..%5Cescape.png", "escape.png")]
    [InlineData("/..%2F..%2Fescape.png", "escape.png")]
    [InlineData("/a%3Ab.png", "a_b.png")]
    [InlineData("/CON.png", "_CON.png")]
    public async Task DownloadAllAsync_WithDangerousName_SavesASafeNameInsideTheFolder(string address, string expected)
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapAll(async context =>
        {
            context.Response.ContentType = "image/png";
            await context.Response.Body.WriteAsync(new byte[] { 1 }, context.RequestAborted);
        });

        await SaveImagesAsync($"""<img src="{address}">""", site.BaseUri);

        Assert.Equal([expected], SavedImages());
        Assert.Empty(Directory.EnumerateFiles(_folder.FullPath));
        Assert.Equal([1], await File.ReadAllBytesAsync(Path.Combine(ImagesFolder, expected), Ct));
    }

    [Fact]
    public async Task DownloadAllAsync_WithSomeFailures_ReturnsAResultForEveryImageInOrder()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/a.png", "image/png", [1]);
        site.MapBytes("/b.png", "image/png", [1]);

        var results = await SaveImagesAsync("""<img src="/a.png"><img src="/missing.png"><img src="/b.png">""", site.BaseUri);

        Assert.Equal(
            [
                new(new(site.BaseUri, "/a.png"), "a.png", Problem: null),
                new(new(site.BaseUri, "/missing.png"), FileName: null, "status 404"),
                new(new(site.BaseUri, "/b.png"), "b.png", Problem: null)
            ],
            results);
    }

    [Fact]
    public async Task DownloadAllAsync_WhenOneImageStalls_SkipsItAndSavesTheOthers()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/good.png", "image/png", [1]);
        site.Map("/stalled.png", async context =>
        {
            context.Response.ContentType = "image/png";
            await context.Response.Body.WriteAsync(new byte[10], context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });

        await SaveImagesAsync(
            """<img src="/stalled.png"><img src="/good.png">""",
            site.BaseUri,
            TestHost.FastLimits with { BodyTimeout = TimeSpan.FromMilliseconds(300) });

        Assert.Equal(["good.png"], SavedImages());
    }

    [Fact]
    public async Task DownloadAllAsync_WithTemporaryServerError_RetriesAndSavesTheImage()
    {
        await using var site = await TestSite.StartAsync(Ct);
        site.Map("/busy.png", async context =>
        {
            if (site.RequestedPaths.Count < 2)
            {
                context.Response.StatusCode = 503;
                return;
            }

            context.Response.ContentType = "image/png";
            await context.Response.Body.WriteAsync(new byte[] { 1 }, context.RequestAborted);
        });

        await SaveImagesAsync("""<img src="/busy.png">""", site.BaseUri);

        Assert.Equal(["busy.png"], SavedImages());
    }

    [Fact]
    public async Task DownloadAllAsync_WhenCancelled_ThrowsAndLeavesNoPartialFile()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        await using var site = await TestSite.StartAsync(Ct);
        site.Map("/slow.png", async context =>
        {
            context.Response.ContentType = "image/png";
            await context.Response.Body.WriteAsync(new byte[10], context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(200));
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => SaveImagesAsync("""<img src="/slow.png">""", site.BaseUri, ct: cancellation.Token));

        Assert.Empty(SavedImages());
    }

    private async Task<IReadOnlyList<ImageResult>> SaveImagesAsync(
        string html, Uri pageUri, ScraperLimits? limits = null, CancellationToken? ct = null)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        var images = ImageExtractor.Extract(document, DocumentBase.Resolve(document, pageUri));

        using var host = TestHost.Create(limits);
        return await host.Services.GetRequiredService<ImageDownloader>().DownloadAllAsync(images, ImagesFolder, ct ?? Ct);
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
