using System.CommandLine;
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

        Command command = new("scrape", Help) { url, output, force, format };
        command.SetAction(async (result, ct) =>
        {
            var options = new ScrapeOptions(
                result.GetRequiredValue(url),
                result.GetValue(output),
                result.GetValue(force),
                result.GetValue(format) == MarkdownFormat ? ContentFormat.Markdown : ContentFormat.Text);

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
}
