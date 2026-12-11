using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.Logging;

namespace ZamanGames.Diagnostics;

/// <summary>
/// Structured file logger: one line per event, stable fields, daily rolling files.
/// Deliberately dependency-free so the app can log before anything else is configured.
/// </summary>
public sealed class ZamanFileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<string, ZamanFileLogger> _loggers = new(StringComparer.Ordinal);

    public ZamanFileLoggerProvider(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
        Directory.CreateDirectory(directory);
    }

    public ILogger CreateLogger(string categoryName) =>
        _loggers.GetOrAdd(categoryName, name => new ZamanFileLogger(name, this));

    public void Dispose()
    {
        lock (_gate)
        {
            _loggers.Clear();
        }
    }

    internal void Write(string category, LogLevel level, string message, Exception? exception, IReadOnlyDictionary<string, object?>? fields)
    {
        var line = new StringBuilder(160)
            .Append(DateTimeOffset.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture))
            .Append(" level=").Append(level.ToString().ToLowerInvariant())
            .Append(" category=").Append(category)
            .Append(" message=").Append('"').Append(message.Replace("\"", "'", StringComparison.Ordinal)).Append('"');

        if (fields is not null)
        {
            foreach (var (key, value) in fields)
            {
                line.Append(' ').Append(key).Append('=').Append(value ?? "null");
            }
        }

        if (exception is not null)
        {
            line.Append(" exception=\"").Append(exception.GetType().Name).Append(": ")
                .Append(exception.Message.Replace("\"", "'", StringComparison.Ordinal)).Append('"');
        }

        var path = Path.Combine(_directory, $"zamangames-{DateTime.UtcNow:yyyyMMdd}.log");
        lock (_gate)
        {
            File.AppendAllText(path, line.AppendLine().ToString(), Encoding.UTF8);
        }
    }
}

internal sealed class ZamanFileLogger : ILogger
{
    private readonly string _category;
    private readonly ZamanFileLoggerProvider _provider;

    public ZamanFileLogger(string category, ZamanFileLoggerProvider provider)
    {
        _category = category;
        _provider = provider;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        var fields = state as IReadOnlyDictionary<string, object?>;
        if (fields is null && eventId.Id != 0)
        {
            fields = new Dictionary<string, object?> { ["event"] = eventId.Name ?? eventId.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        }

        _provider.Write(_category, logLevel, formatter(state, exception), exception, fields);
    }
}

public static class ZamanLogging
{
    /// <summary>Default log directory, kept next to the user's data, never inside Program Files.</summary>
    public static string DefaultLogDirectory(string dataRoot) => Path.Combine(dataRoot, "logs");

    public static ILoggingBuilder AddZamanFile(this ILoggingBuilder builder, string directory)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddProvider(new ZamanFileLoggerProvider(directory));
        return builder;
    }
}
