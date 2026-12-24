using Microsoft.Extensions.Logging;

namespace ConsoleWebScraper.Logging;

/// <summary>
/// Writes the log to a file in the output folder. That folder does not exist yet when logging starts,
/// so messages are kept in memory until <see cref="Open"/>.
/// </summary>
internal sealed class FileLoggerProvider(TimeProvider clock) : ILoggerProvider
{
    private readonly Lock _gate = new();
    private readonly List<string> _pending = [];
    private StreamWriter? _writer;
    private bool _disposed;

    public ILogger CreateLogger(string categoryName) => new FileLogger(this);

    /// <summary>Starts writing to the file, or moves on to another one.</summary>
    public void Open(string path)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            // Others may read the log while the scrape is running.
            var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            _writer?.Dispose();
            _writer = new StreamWriter(file) { AutoFlush = true };

            _pending.ForEach(_writer.WriteLine);
            _pending.Clear();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _writer?.Dispose();
            _writer = null;
        }
    }

    internal void Write(LogLevel level, string message, Exception? exception)
    {
        var entry = $"[{clock.GetLocalNow():yyyy-MM-dd HH:mm:ss}] [{level}] {message}";
        if (exception is not null)
        {
            entry += Environment.NewLine + exception;
        }

        lock (_gate)
        {
            if (_writer is not null)
            {
                _writer.WriteLine(entry);
            }
            else if (!_disposed)
            {
                _pending.Add(entry);
            }
        }
    }
}
