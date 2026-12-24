# ConsoleWebScraper

[![CI](https://github.com/TheMysteriousStranger90/ConsoleWebScraper/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/TheMysteriousStranger90/ConsoleWebScraper/actions/workflows/ci.yml)

![The menu of ConsoleWebScraper](Screenshots/Screen1.png)

ConsoleWebScraper is a command-line tool that saves the links, the text and the images of a web page to a folder. Use it from a script, or start it without arguments and use the menu. It is written in C# for .NET 10.

## Installation

Download `ConsoleWebScraper.exe` from [GitHub Releases](https://github.com/TheMysteriousStranger90/ConsoleWebScraper/releases/latest) or [SourceForge](https://sourceforge.net/projects/consolewebscraper/files/latest/download). It is a single file for 64-bit Windows. You don't need to install .NET or run it as administrator.

The `scrape` command needs version 1.4.0 or later. Older versions have only the menu.

## Usage

### Command

```
ConsoleWebScraper scrape <url> [--output <dir>] [--force] [--only <parts>] [--format text|markdown]
```

| Argument | Meaning |
|---|---|
| `<url>` | Address of the page. It must start with `http://` or `https://`. |
| `-o`, `--output <dir>` | Folder for the result. Without it, each run creates `WebScrapperProject\<yyyyMMddHHmmss>` on your desktop. |
| `--force` | Use the folder even if it is not empty. Files with the same names are overwritten, all others stay. |
| `--only <parts>` | What to save, separated by commas: `links`, `text`, `images`. By default, everything. Without `images` the program requests only the page itself, which is much faster on pages with many images. |
| `--format text\|markdown` | How to save the text of the page: `Content.txt` with one paragraph per line (default), or `Content.md` with headings, lists and code blocks. |

Examples:

```powershell
.\ConsoleWebScraper.exe scrape https://example.com
.\ConsoleWebScraper.exe scrape https://example.com --output C:\data\example
.\ConsoleWebScraper.exe scrape https://example.com --output C:\data\example --force
.\ConsoleWebScraper.exe scrape https://example.com --output C:\data\markdown --format markdown
.\ConsoleWebScraper.exe scrape https://example.com --output C:\data\links --only links,text
```

Press Ctrl+C to stop. Files that are already complete stay in the folder.

### Menu

Start the program without arguments in a terminal. Press `1` and enter an address to save a page, or `0` to quit.

### In scripts

The command prints only the path of the result folder to stdout. The log and the errors go to stderr.

```powershell
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$folder = .\ConsoleWebScraper.exe scrape https://example.com --output C:\data\example
if ($LASTEXITCODE -eq 0) {
    Get-Content (Join-Path $folder 'Content.txt')
}
```

Keep the first line if the path can contain letters outside the code page of your console, such as Cyrillic. Without it, Windows can replace them in the printed path.

| Exit code | Meaning |
|---|---|
| 0 | The page was saved. Some of its images may have failed: see `scraper.log`. |
| 1 | Wrong arguments or an unexpected error. |
| 2 | The address is not a valid `http` or `https` URL. |
| 3 | The output folder is not empty, or cannot be written. |
| 4 | No answer from the site: DNS, connection or timeout. |
| 5 | The site answered with an error status, such as 404. |
| 6 | The answer is not an HTML page, or the page is too large or too complex. |
| 130 | Cancelled with Ctrl+C. |

## Result

```
<dir>/
  List.txt      links of the page, one full address per line, without repeats
  Content.txt   visible text of the page, or Content.md with --format markdown
  Images/       images of the page
  scraper.log   what was saved, skipped or retried
```

- Relative links are saved as full addresses. Only `http` and `https` links are saved.
- Each paragraph, heading, list item and table row is one line of `Content.txt`. The cells of a row are separated by ` | `.
- Images with the same name get a number: `logo.png`, `logo-2.png`.
- If the page itself cannot be loaded, no folder is created.

## Limits

- The program doesn't run JavaScript, so content that a page loads with scripts is missing.
- It saves one page and doesn't follow links.
- Pages are limited to 20 MB and images to 50 MB. At most 5 images are downloaded at once.
- Some sites block automated requests.

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet build
dotnet test
dotnet run --project src/ConsoleWebScraper -- scrape https://example.com --output out
```

To build the single-file program:

```powershell
dotnet publish src/ConsoleWebScraper -c Release -r win-x64 -o publish
```

## Contributing

Pull requests are welcome. For major changes, please open an issue first to discuss what you would like to change.

## Author

Bohdan Harabadzhyu (Bogdan Garabagiu)

## License

This project is licensed under the terms of the GNU General Public License v3.0 (GPL-3.0) - see the [LICENSE](LICENSE) file for details.

## SourceForge

[![Download ConsoleWebScraper](https://a.fsdn.com/con/app/sf-download-button)](https://sourceforge.net/projects/consolewebscraper/files/latest/download)

## YouTube Review
<details>
<summary>Watch Video Review</summary>

[![YouTube](http://i.ytimg.com/vi/ty4IQVZIEPg/hqdefault.jpg)](https://www.youtube.com/watch?v=ty4IQVZIEPg)
</details>
