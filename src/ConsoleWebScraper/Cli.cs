using System.CommandLine;
using System.CommandLine.Invocation;
using ConsoleWebScraper.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace ConsoleWebScraper;

/// <summary>Parses the arguments and runs the command.</summary>
internal static class Cli
{
    /// <param name="args">The command line, without the program name.</param>
    /// <param name="configuration">Where to write. Tests use it to capture the output.</param>
    /// <param name="configureServices">Replaces services in tests.</param>
    /// <param name="ct">Stops the command like Ctrl+C does.</param>
    /// <returns>One of <see cref="ExitCodes"/>.</returns>
    public static async Task<int> RunAsync(
        IReadOnlyList<string> args,
        InvocationConfiguration? configuration = null,
        Action<IServiceCollection>? configureServices = null,
        CancellationToken ct = default)
    {
        configuration ??= new InvocationConfiguration();
        RootCommand root = new("Saves the links, the text and the images of a web page to a folder.")
        {
            ScrapeCommand.Create(configureServices)
        };

        var result = root.Parse(args);
        if (result.Action is not ParseErrorAction parseError)
        {
            return await result.InvokeAsync(configuration, ct);
        }

        // Both go to stdout, where a script expects only the result.
        parseError.ShowHelp = false;
        parseError.ShowTypoCorrections = false;
        var exitCode = await result.InvokeAsync(configuration, ct);
        await configuration.Error.WriteLineAsync("Run with --help to see the usage.");
        return exitCode;
    }
}
