using ConsoleWebScraper;
using ConsoleWebScraper.Commands;

if (args is [] && Terminal.IsInteractive)
{
    var menu = new Menu(
        Console.In,
        Console.Error,
        readKey: () => Console.ReadKey(intercept: true).KeyChar,
        scrape: url => Cli.RunAsync(["scrape", url.AbsoluteUri]));
    await menu.RunAsync();
    return ExitCodes.Success;
}

return await Cli.RunAsync(args);
