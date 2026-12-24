using System.Text.Json.Serialization;

namespace ConsoleWebScraper.Services;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(ScrapeReport))]
internal sealed partial class ScrapeReportContext : JsonSerializerContext;
