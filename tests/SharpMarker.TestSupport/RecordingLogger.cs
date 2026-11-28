using Microsoft.Extensions.Logging;

namespace SharpMarker.TestSupport;

/// <summary>Keeps every formatted log entry, so a test can assert what a component reported.</summary>
internal sealed class RecordingLogger : ILogger
{
    private readonly List<(LogLevel Level, string Message, Exception? Error)> _entries = [];

    public IReadOnlyList<(LogLevel Level, string Message, Exception? Error)> Entries
    {
        get
        {
            lock ( _entries )
            {
                return [.. _entries];
            }
        }
    }

    public IReadOnlyList<string> Warnings =>
    [
        .. Entries
            .Where( entry => entry.Level == LogLevel.Warning )
            .Select( entry => entry.Message )
    ];

    public IDisposable? BeginScope<TState>( TState state ) where TState : notnull => null;

    public bool IsEnabled( LogLevel logLevel ) => true;

    public void Log<TState>( LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter )
    {
        lock ( _entries )
        {
            _entries.Add( (logLevel, formatter( state, exception ), exception) );
        }
    }
}
