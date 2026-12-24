using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Logging;

internal sealed class FileLogger(FileLoggerProvider provider) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    // Levels are filtered by the logging framework before a message gets here.
    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        provider.Write(logLevel, formatter(state, exception), exception);
}
