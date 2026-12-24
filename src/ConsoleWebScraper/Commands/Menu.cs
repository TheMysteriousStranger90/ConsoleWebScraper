using ConsoleWebScraper.Services;

namespace ConsoleWebScraper.Commands;

/// <summary>The menu shown when the app starts without arguments in a terminal.</summary>
/// <param name="input">Where addresses are typed.</param>
/// <param name="screen">Prompts go to stderr, because stdout carries only results.</param>
/// <param name="readKey">Waits for one key.</param>
/// <param name="scrape">Runs the scrape command and returns its exit code.</param>
internal sealed class Menu(TextReader input, TextWriter screen, Func<char> readKey, Func<Uri, Task<int>> scrape)
{
    public async Task RunAsync()
    {
        Printer.StartPage(screen);
        while (true)
        {
            Printer.MainMenu(screen);
            switch (readKey())
            {
                case '1':
                    if (AskForUrl() is not { } url)
                    {
                        return;
                    }

                    screen.WriteLine(await scrape(url) switch
                    {
                        ExitCodes.Success => "Created",
                        ExitCodes.Cancelled => "Cancelled",
                        _ => "Failed"
                    });
                    break;
                case '0':
                    return;
                default:
                    screen.WriteLine("\nUnknown command.\n");
                    break;
            }
        }
    }

    /// <returns>Null when the input has ended.</returns>
    private Uri? AskForUrl()
    {
        while (true)
        {
            screen.WriteLine("Please enter a valid URL:");
            if (input.ReadLine() is not { } line)
            {
                return null;
            }

            if (PageAddress.Parse(line) is { } url)
            {
                return url;
            }

            screen.WriteLine("The URL you entered is not valid. Please try again.");
        }
    }
}
