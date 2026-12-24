using System.CommandLine;
using System.CommandLine.Parsing;
using ConsoleWebScraper.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ConsoleWebScraper.Commands;

internal static class ScrapeCommand
{
    private const string Help = """
        Saves the links, the text and the images of a web page to a folder. Prints the path of the folder.

        Exit codes:
          0    saved, even if some images failed
          1    wrong arguments or unexpected error
          2    the URL is not a valid http/https address
          3    the output folder is not empty or cannot be written
          4    no answer from the site (DNS, connection, timeout)
          5    the site answered with an error status
          6    not an HTML page, or the page is too large or too complex
          130  cancelled with Ctrl+C
        """;

    private const string TextFormat = "text";
    private const string MarkdownFormat = "markdown";

    public static Command Create(Action<IServiceCollection>? configureServices)
    {
        Argument<string> url = new("url") { Description = "Address of the page, starting with http:// or https://" };
        Option<string?> output = new("--output", "-o")
        {
            Description = "Folder for the result [default: WebScrapperProject/<date and time> on the desktop]",
            HelpName = "dir"
        };
        output.Validators.Add(result =>
        {
            if (string.IsNullOrWhiteSpace(result.GetValue(output)))
            {
                result.AddError("--output needs the path of a folder.");
            }
        });
        Option<bool> force = new("--force")
        {
            Description = "Use the output folder even if it is not empty; files with the same names are overwritten"
        };

        Option<string> format = new("--format")
        {
            Description = "How to save the text: Content.txt with one paragraph per line, or Content.md with headings and lists",
            DefaultValueFactory = _ => TextFormat
        };
        format.AcceptOnlyFromAmong(TextFormat, MarkdownFormat);

        Option<ContentParts> only = new("--only")
        {
            Description = "What to save, separated by commas: links, text, images [default: all]",
            HelpName = "parts",
            CustomParser = ParseParts
        };

        Command command = new("scrape", Help) { url, output, force, only, format };
        command.SetAction(async (result, ct) =>
        {
            var options = new ScrapeOptions(
                result.GetRequiredValue(url),
                result.GetValue(output),
                result.GetValue(force),
                result.GetValue(format) == MarkdownFormat ? ContentFormat.Markdown : ContentFormat.Text,
                result.GetResult(only) is null ? ContentParts.All : result.GetValue(only));

            using var folderPath = new StringWriter();
            int exitCode;
            using (var host = AppHost.Build(configureServices))
            {
                exitCode = await host.Services.GetRequiredService<ScrapeHandler>().RunAsync(options, folderPath, ct);
            }

            // The log is written in the background until the host is disposed.
            // Printing the path only now keeps it out of the middle of a log line in a terminal.
            await result.InvocationConfiguration.Output.WriteAsync(folderPath.ToString());
            return exitCode;
        });
        return command;
    }

    private static ContentParts ParseParts(ArgumentResult result)
    {
        var parts = ContentParts.None;
        foreach (var name in result.Tokens[0].Value.Split(
            ',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var part = name.ToLowerInvariant() switch
            {
                "links" => ContentParts.Links,
                "text" => ContentParts.Text,
                "images" => ContentParts.Images,
                _ => ContentParts.None
            };
            if (part == ContentParts.None)
            {
                result.AddError($"--only does not know '{name}'. Use links, text or images, separated by commas.");
                return ContentParts.None;
            }

            parts |= part;
        }

        if (parts == ContentParts.None)
        {
            result.AddError("--only needs at least one of links, text, images.");
        }

        return parts;
    }
}
