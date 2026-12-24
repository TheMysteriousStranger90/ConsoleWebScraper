using System.Diagnostics;
using System.Reflection;
using ConsoleWebScraper.Tests.Infrastructure;

namespace ConsoleWebScraper.Tests;

/// <summary>Starts the real program the way a script does, with every stream redirected.</summary>
public sealed class ProgramTests
{
    private static readonly string _programPath = Path.GetFullPath(
        typeof(ProgramTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(metadata => metadata.Key == "ProgramPath").Value!.Replace('\\', Path.DirectorySeparatorChar));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Main_WithoutArgumentsInAScript_FailsInsteadOfWaitingForAKey()
    {
        var (exitCode, output, error) = await RunAsync();

        Assert.Equal(1, exitCode);
        Assert.Empty(output);
        Assert.Contains("--help", error);
    }

    [Fact]
    public async Task Main_WithScrape_WritesTheFolderToStdoutAndTheLogToStderr()
    {
        using var folder = new TempFolder();
        var target = folder.Combine("result");
        await using var site = await TestSite.StartAsync(Ct);
        site.MapBytes("/", "text/html", "<p>hello</p>"u8.ToArray());

        var (exitCode, output, error) = await RunAsync("scrape", site.BaseUri.AbsoluteUri, "--output", target);

        Assert.Equal(0, exitCode);
        Assert.Equal(target + Environment.NewLine, output);
        Assert.Contains("Saved 0 of 0 images", error);
        Assert.DoesNotContain('\u001b', error);
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(params string[] args)
    {
        var start = new ProcessStartInfo("dotnet", [_programPath, .. args])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(Ct);
        var error = process.StandardError.ReadToEndAsync(Ct);
        try
        {
            await process.WaitForExitAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }

        return (process.ExitCode, await output, await error);
    }
}
