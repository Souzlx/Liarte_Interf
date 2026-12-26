using System.Globalization;
using Microsoft.Extensions.Logging;

namespace LIARTE.Desktop.Services;

/// <summary>
/// Diário local por dia, com retenção curta. Registra eventos e falhas técnicas; valores, filtros e
/// registros consultados nunca são enviados ao log.
/// </summary>
internal sealed class FileLoggerProvider : ILoggerProvider
{
    private const int RetainedFiles = 7;
    private const long MaximumBytes = 5 * 1024 * 1024;
    private readonly string _directory;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();

    public FileLoggerProvider(string directory, TimeProvider time)
    {
        _directory = directory;
        _time = time;
        Directory.CreateDirectory(directory);
        foreach (var old in Directory.GetFiles(directory, "liarte-????-??-??.log").OrderDescending(StringComparer.Ordinal).Skip(RetainedFiles))
        {
            File.Delete(old);
        }
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
    }

    private void Write(string category, LogLevel level, string message, Exception? exception)
    {
        var now = _time.GetLocalNow();
        var line = string.Create(CultureInfo.InvariantCulture, $"{now:yyyy-MM-dd HH:mm:ss.fff} {level} {category}: {message}{(exception is null ? "" : Environment.NewLine + exception)}{Environment.NewLine}");
        var file = new FileInfo(Path.Combine(_directory, string.Create(CultureInfo.InvariantCulture, $"liarte-{now:yyyy-MM-dd}.log")));
        lock (_lock)
        {
            try
            {
                if (!file.Exists || file.Length < MaximumBytes)
                {
                    File.AppendAllText(file.FullName, line);
                }
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
                // Uma falha do diário não pode interromper o aplicativo.
            }
        }
    }

    private sealed class FileLogger(FileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                owner.Write(category, logLevel, formatter(state, exception), exception);
            }
        }
    }
}
