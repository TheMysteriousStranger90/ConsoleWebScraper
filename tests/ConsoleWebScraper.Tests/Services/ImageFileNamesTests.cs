using System.Text;
using ConsoleWebScraper.Services;

namespace ConsoleWebScraper.Tests.Services;

public sealed class ImageFileNamesTests
{
    [Theory]
    [InlineData("logo.png", "logo", ".png")]
    [InlineData("Photo.JPEG", "Photo", ".JPEG")]
    [InlineData("photo.v2", "photo.v2", null)]
    [InlineData("setup.exe", "setup.exe", null)]
    [InlineData("my%20cat.png", "my cat", ".png")]
    [InlineData("%D0%BA%D1%96%D1%82.png", "кіт", ".png")]
    [InlineData("logo.png?size=/etc/passwd", "logo", ".png")]
    [InlineData("", "image", null)]
    [InlineData(".png", "image", ".png")]
    [InlineData("...", "image", null)]
    public void Assign_WithAddress_UsesTheLastSegment(string segment, string name, string? extension)
    {
        var file = Assign(segment);

        Assert.Equal((name, extension), (file.Name, file.Extension));
    }

    [Theory]
    [InlineData("..%5C..%5Cx.png", "x")]
    [InlineData("..%2F..%2Fx.png", "x")]
    [InlineData("C%3A%5CWindows%5Cx.png", "x")]
    [InlineData("a%3Ab.png", "a_b")]
    [InlineData("a%3C%3E%22%7C%3F%2Ab.png", "a______b")]
    [InlineData("a%00%0A%7Fb.png", "a___b")]
    [InlineData("a%E2%80%AEgnp.png", "a_gnp")]
    [InlineData(".hidden.png", "hidden")]
    [InlineData("name%20.%20.png", "name")]
    [InlineData("CON.png", "_CON")]
    [InlineData("nul", "_nul")]
    [InlineData("com1.tar.png", "_com1.tar")]
    [InlineData("LPT%C2%B9.png", "_LPT¹")]
    [InlineData("console.png", "console")]
    public void Assign_WithDangerousAddress_MakesTheNameSafe(string segment, string expected)
    {
        var file = Assign(segment);

        Assert.Equal(expected, file.Name);
    }

    [Fact]
    public void Assign_WithSameNames_AddsNumbersInPageOrder()
    {
        var files = ImageFileNames.Assign(
        [
            new("https://a.test/logo.png"), new("https://b.test/LOGO.png"), new("https://c.test/logo.svg"),
            new("https://d.test/logo-2.png")
        ]);

        Assert.Equal(["logo", "LOGO-2", "logo-3", "logo-2-2"], files.Select(file => file.Name));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("界")]
    [InlineData("😀")]
    public void Assign_WithVeryLongName_FitsTheFileSystemLimit(string character)
    {
        var longName = Uri.EscapeDataString(string.Concat(Enumerable.Repeat(character, 1000)));

        var file = Assign($"{longName}.png");

        Assert.InRange(Encoding.UTF8.GetByteCount(file.Name), 190, 200);
        Assert.DoesNotContain('\uFFFD', file.Name);
    }

    [Theory]
    [InlineData("image/png", ".png")]
    [InlineData("IMAGE/JPEG", ".jpg")]
    [InlineData("image/x-unknown", ".bin")]
    [InlineData(null, ".bin")]
    public void ExtensionFor_WithMediaType_ReturnsAKnownExtension(string? mediaType, string expected)
    {
        var extension = ImageFileNames.ExtensionFor(mediaType);

        Assert.Equal(expected, extension);
    }

    private static ImageFile Assign(string segment) =>
        Assert.Single(ImageFileNames.Assign([new Uri($"https://example.com/images/{segment}")]));
}
