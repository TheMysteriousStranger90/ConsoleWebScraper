namespace ConsoleWebScraper.Tests.Infrastructure;

/// <summary>For tests that replace Console.Out or Console.Error: those are shared by the whole process.</summary>
[CollectionDefinition(nameof(ConsoleCollection), DisableParallelization = true)]
public sealed class ConsoleCollection;
