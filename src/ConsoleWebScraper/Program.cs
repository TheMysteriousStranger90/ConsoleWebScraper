using System.Text;
using ConsoleWebScraper;
using ConsoleWebScraper.Commands;
using Microsoft.Extensions.DependencyInjection;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

using var host = AppHost.Build();
await host.Services.GetRequiredService<Client>().RunAsync();
