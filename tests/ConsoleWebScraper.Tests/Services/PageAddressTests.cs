using ConsoleWebScraper.Services;

namespace ConsoleWebScraper.Tests.Services;

public sealed class PageAddressTests
{
    [Theory]
    [InlineData("https://example.com", "https://example.com/")]
    [InlineData("  http://example.com/a?b=1&amp;c=2 ", "http://example.com/a?b=1&amp;c=2")]
    [InlineData("HTTP://127.0.0.1:8080/x", "http://127.0.0.1:8080/x")]
    [InlineData("https://приклад.укр/шлях", "https://приклад.укр/%D1%88%D0%BB%D1%8F%D1%85")]
    public void Parse_WithWebAddress_ReturnsIt(string text, string expected)
    {
        var url = PageAddress.Parse(text);

        Assert.Equal(expected, url?.AbsoluteUri);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("example.com")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\Windows")]
    [InlineData("ftp://example.com/")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://")]
    public void Parse_WithAnythingElse_ReturnsNull(string? text)
    {
        var url = PageAddress.Parse(text);

        Assert.Null(url);
    }
}
