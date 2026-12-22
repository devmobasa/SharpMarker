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
    /// <param name="time">The clock each line is stamped with, in local time, and the wait before a failed log is tried again.</param>
    /// <param name="required">The user chose this file, so a file that cannot be opened is an error. Otherwise the log starts as failed.</param>
    public FileLoggerProvider( string path, LogLevel minimumLevel, TimeProvider time, bool required = false )
    {
        ArgumentException.ThrowIfNullOrEmpty( path );

        _minimumLevel = minimumLevel;
        _time = time;
        _writer = new FileLoggerWriter( path, required, time );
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
    /// The log file: open, failed until it can be written again, or closed with the provider. While failed, entries are counted and dropped,
    /// and a later entry tries the file again at most once a minute. Entries after the close are dropped, as untracked tasks may still log
    /// while the application ends. A file that grows past its limit is rotated, at start and while running.
    /// </summary>
    private sealed class FileLoggerWriter : IDisposable
    {
        /// <summary>The size a log file is rotated at; three earlier files are kept beside it.</summary>
        private const long RotateBytes = 5 * 1024 * 1024;

        private const int KeptFiles = 3;

        private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes( 1 );

        private enum LogFileState
        {
            Open, Failed, Closed
        }

        private readonly object _syncRoot = new( );

        private readonly string _path;

        private readonly TimeProvider _time;

        /// <summary>The open file, or null while the log has failed.</summary>
        private StreamWriter? _writer;

        private LogFileState _state;

        private long _failedAt;

        private long _lost;

        public FileLoggerWriter( string path, bool required, TimeProvider time )
        {
            _path = Path.GetFullPath( path );
            _time = time;
            try
            {
                _writer = Open( );
            }
            catch ( Exception error ) when ( !required && IsFileFailure( error ) )
            {
                Fail( error );
            }
        }

        public void WriteLine( DateTimeOffset timestamp, LogLevel level, string category, int eventId, string message, Exception? exception )
        {
            lock ( _syncRoot )
            {
                if ( _state == LogFileState.Closed )
                {
                    return;
                }

                if ( _state == LogFileState.Failed && _time.GetElapsedTime( _failedAt ) < RetryInterval )
                {
                    _lost++;

                    return;
                }

                try
                {
                    var writer = _writer ?? Reopen( timestamp );
                    WriteEntry( writer, timestamp, level, category, eventId, message );

                    if ( exception is not null )
                    {
                        writer.WriteLine( exception );
                    }
                }
                catch ( Exception error ) when ( IsFileFailure( error ) )
                {
                    _lost++;
                    Fail( error );

                    return;
                }

                RotateWhenFull( );
            }
        }

        private static void WriteEntry( StreamWriter writer, DateTimeOffset timestamp, LogLevel level, string category, int eventId, string message ) =>
            writer.WriteLine( "{0:yyyy-MM-dd HH:mm:ss.fff zzz} [{1}] {2} ({3}) - {4}", timestamp, level, category, eventId, message );

        /// <summary>Opens the file again after a failure and says how many entries it misses. The log stays failed until that line is written.</summary>
        private StreamWriter Reopen( DateTimeOffset timestamp )
        {
            var writer = Open( );
            _writer = writer;
            if ( _lost > 0 )
            {
                WriteEntry( writer, timestamp, LogLevel.Warning, BuildInfo.ProductName, 0, $"Log entries lost while the file could not be written: {_lost}" );
            }

            _lost = 0;
            _state = LogFileState.Open;

            return writer;
        }

        /// <summary>Closes the file until the next try. Standard error hears of the first failure only, not of each failed try.</summary>
        private void Fail( Exception error )
        {
            CloseFailedFile( );
            _failedAt = _time.GetTimestamp( );
            if ( _state == LogFileState.Open )
            {
                Console.Error.WriteLine( "File logging stopped: " + error.Message );
            }

            _state = LogFileState.Failed;
        }

        private void CloseFailedFile( )
        {
            try
            {
                _writer?.Dispose( );
            }
            catch ( IOException )
            {
                // What the file could not take is lost already.
            }

            _writer = null;
        }

        private static bool IsFileFailure( Exception error ) => error is IOException or UnauthorizedAccessException;

        public void Dispose( )
        {
            lock ( _syncRoot )
            {
                if ( _state == LogFileState.Closed )
                {
                    return;
                }

                _state = LogFileState.Closed;
                _writer?.Dispose( );
            }
        }

        /// <summary>The file has reached its limit. A device such as /dev/full has no position, so it is never rotated.</summary>
        private bool IsFull( ) => _writer?.BaseStream is { CanSeek: true, Position: >= RotateBytes };

        /// <summary>A daemon runs for weeks, so the file it writes is rotated in place as well as at start.</summary>
        private void RotateWhenFull( )
        {
            if ( !IsFull( ) )
            {
                return;
            }

            try
            {
                _writer?.Dispose( );
                _writer = null;
                _writer = Open( );
            }
            catch ( Exception error ) when ( IsFileFailure( error ) )
            {
                Fail( error );
            }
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

        /// <summary>Opens the file for appending, in a folder made when needed, after moving a full file aside.</summary>
        private StreamWriter Open( )
        {
            EnsureDirectory( _path );
            if ( File.Exists( _path ) && new FileInfo( _path ).Length >= RotateBytes )
            {
                Rotate( );
            }

            // Without a buffer in the stream, closing after a failed write has nothing left to write.
            var stream = new FileStream( _path, FileMode.Append, FileAccess.Write, FileShare.Read, bufferSize: 0 );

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
