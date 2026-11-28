using System;
using System.IO;
using System.Text;
using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.App.Logging;

internal sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly FileLoggerWriter _writer;

    private readonly LogLevel _minimumLevel;

    private readonly TimeProvider _time;

    /// <param name="path">The log file, resolved already: the --log-file path or the profile's; it is not expanded again.</param>
    /// <param name="time">The clock each line is stamped with, in local time.</param>
    public FileLoggerProvider( string path, LogLevel minimumLevel, TimeProvider time )
    {
        ArgumentException.ThrowIfNullOrEmpty( path );

        _minimumLevel = minimumLevel;
        _time = time;
        _writer = new FileLoggerWriter( path );
    }

    public ILogger CreateLogger( string categoryName ) => new FileLogger( categoryName, _writer, _minimumLevel, _time );

    public void Dispose( )
    {
        _writer.Dispose( );
    }

    private sealed class FileLogger : ILogger
    {
        private readonly string _categoryName;

        private readonly FileLoggerWriter _writer;

        private readonly LogLevel _minimumLevel;

        private readonly TimeProvider _time;

        public FileLogger( string categoryName, FileLoggerWriter writer, LogLevel minimumLevel, TimeProvider time )
        {
            _categoryName = categoryName;
            _writer = writer;
            _minimumLevel = minimumLevel;
            _time = time;
        }

        public IDisposable BeginScope<TState>( TState state ) where TState : notnull => NullScope.Instance;

        public bool IsEnabled( LogLevel logLevel ) => logLevel >= _minimumLevel;

        public void Log<TState>( LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter )
        {
            if ( !IsEnabled( logLevel ) )
            {
                return;
            }

            if ( formatter is null )
            {
                throw new ArgumentNullException( nameof( formatter ) );
            }

            var message = formatter( state, exception );
            _writer.WriteLine( _time.GetLocalNow( ), logLevel, _categoryName, eventId.Id, message, exception );
        }
    }

    /// <summary>
    /// The log file: open, failed for good after a write error, or closed with the provider. Writes in the last two states do nothing, as
    /// untracked tasks may still log while the application ends. A file that grows past its limit is rotated, at start and while running.
    /// </summary>
    private sealed class FileLoggerWriter : IDisposable
    {
        /// <summary>The size a log file is rotated at; three earlier files are kept beside it.</summary>
        private const long RotateBytes = 5 * 1024 * 1024;

        private const int KeptFiles = 3;

        private enum LogFileState
        {
            Open, Failed, Closed
        }

        private readonly object _syncRoot = new( );

        private readonly string _path;

        private StreamWriter _writer;

        private LogFileState _state;

        public FileLoggerWriter( string path )
        {
            _path = Path.GetFullPath( path );
            EnsureDirectory( _path );
            if ( File.Exists( _path ) && new FileInfo( _path ).Length > RotateBytes )
            {
                Rotate( );
            }

            _writer = Open( );
        }

        public void WriteLine( DateTimeOffset timestamp, LogLevel level, string category, int eventId, string message, Exception? exception )
        {
            lock ( _syncRoot )
            {
                if ( _state != LogFileState.Open )
                {
                    return;
                }

                try
                {
                    _writer.WriteLine( "{0:yyyy-MM-dd HH:mm:ss.fff zzz} [{1}] {2} ({3}) - {4}", timestamp, level, category, eventId, message );

                    if ( exception is not null )
                    {
                        _writer.WriteLine( exception );
                    }

                    if ( IsFull( ) )
                    {
                        RotateOpenFile( );
                    }
                }
                catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
                {
                    _state = LogFileState.Failed;
                    Console.Error.WriteLine( "File logging stopped: " + error.Message );
                }
            }
        }

        public void Dispose( )
        {
            lock ( _syncRoot )
            {
                if ( _state == LogFileState.Closed )
                {
                    return;
                }

                var failed = _state == LogFileState.Failed;
                _state = LogFileState.Closed;
                try
                {
                    _writer.Dispose( );
                }
                catch ( IOException ) when ( failed )
                {
                }
            }
        }

        /// <summary>The file has reached its limit. A device such as /dev/full has no position, so it is never rotated.</summary>
        private bool IsFull( ) => _writer.BaseStream is { CanSeek: true, Position: >= RotateBytes };

        /// <summary>A daemon runs for weeks, so the file it writes is rotated in place as well as at start.</summary>
        private void RotateOpenFile( )
        {
            _writer.Dispose( );
            Rotate( );
            _writer = Open( );
        }

        private void Rotate( )
        {
            for ( var index = KeptFiles - 1; index >= 0; index-- )
            {
                var source = index == 0 ? _path : _path + ConfigTokens.StorageNames.CurrentDirectory + index;
                if ( File.Exists( source ) )
                {
                    File.Move( source, _path + ConfigTokens.StorageNames.CurrentDirectory + (index + 1), overwrite: true );
                }
            }
        }

        private StreamWriter Open( )
        {
            var stream = new FileStream( _path, FileMode.Append, FileAccess.Write, FileShare.Read );

            return new StreamWriter( stream, new UTF8Encoding( encoderShouldEmitUTF8Identifier: false ) ) { AutoFlush = true };
        }

        private static void EnsureDirectory( string path )
        {
            var directory = Path.GetDirectoryName( path );
            if ( !string.IsNullOrEmpty( directory ) )
            {
                Directory.CreateDirectory( directory );
            }
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new( );

        private NullScope( )
        {
        }

        public void Dispose( )
        {
        }
    }
}
