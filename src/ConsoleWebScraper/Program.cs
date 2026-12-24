using ConsoleWebScraper;
using ConsoleWebScraper.Commands;
using Microsoft.Extensions.DependencyInjection;

using var host = AppHost.Build();
await host.Services.GetRequiredService<Client>().RunAsync();
