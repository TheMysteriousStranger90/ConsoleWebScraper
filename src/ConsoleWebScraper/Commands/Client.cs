using ConsoleWebScraper.Presentation;

namespace ConsoleWebScraper.Commands;

internal sealed class Client(Controller controller)
{
    public async Task RunAsync()
    {
        Printer.StartPage();
        while (true)
        {
            Printer.MainMenu();
            switch (Console.ReadKey(true).KeyChar)
            {
                case '1':
                    Console.WriteLine(await controller.ScrapeAsync(CancellationToken.None));
                    break;
                case '0':
                    return;
                default:
                    Console.WriteLine("\nUnknown command.\n");
                    break;
            }
        }
    }
}
