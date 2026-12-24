namespace ConsoleWebScraper.Commands;

internal static class Printer
{
    public static void StartPage(TextWriter screen)
    {
        Console.ForegroundColor = ConsoleColor.Green;

        string title = @"
 ##   ##           ###       #####
 ##   ##            ##      ##   ##
 ##   ##   ####     ##      #         ####    ######    ####    ######    ####    ######
 ## # ##  ##  ##    #####    #####   ##  ##    ##  ##      ##    ##  ##  ##  ##    ##  ##
 #######  ######    ##  ##       ##  ##        ##       #####    ##  ##  ######    ##
 ### ###  ##        ##  ##  ##   ##  ##  ##    ##      ##  ##    #####   ##        ##
 ##   ##   #####   ######    #####    ####    ####      #####    ##       #####   ####
                                                                ####
                                                      
";
        screen.WriteLine(title);

        string text = "Menu guide:\n";
        screen.WriteLine(text);

        Console.ResetColor();
    }

    public static void MainMenu(TextWriter screen)
    {
        Console.ForegroundColor = ConsoleColor.White;

        string menu = "\n1 --> Activate command\n";
        menu += "0 --> Quit\n";
        screen.WriteLine(menu);

        Console.ResetColor();
    }
}
