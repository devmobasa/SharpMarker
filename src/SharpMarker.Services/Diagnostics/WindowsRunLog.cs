using System.Globalization;
using System.Text;
using System.Threading.Channels;
using SharpMarker.Config;
using SharpMarker.Foundation;

namespace SharpMarker.Services.Diagnostics;

public enum WindowsLogHost
{
    Preview, Configurator
}

public enum WindowsLogStatus
{
    Starting, Writing, Disabled, Unavailable, RotationBlocked
}

/// <summary>A bounded diagnostic writer for one admitted app or Settings process on Windows, and for the app on macOS.</summary>
public sealed class WindowsRunLog : IDisposable
{
    private readonly Channel<LogEntry> _entries = Channel.CreateBounded<LogEntry>(
        new BoundedChannelOptions( 256 ) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait } );

    private readonly Task _writer;

    private readonly TimeProvider _time;

    private long _dropped;

    private int _disposed;

    private int _status;

    public WindowsRunLog( AppPaths paths, WindowsLogHost host, TimeProvider time, string? configPath = null )
    {
        _time = time;
        _writer = Task.Run( ( ) => WriteAsync( paths, host, configPath ) );
    }

    public static string DirectoryFor( AppPaths paths ) => Path.Combine( paths.StateDirectory, "logs" );

    /// <summary>The first line of each run's log, which names the app that wrote it.</summary>
    internal static string Heading( WindowsLogHost host ) => host == WindowsLogHost.Configurator
        ? $"# {BuildInfo.ProductName} Settings diagnostic log ({SystemName})"
        : $"# {BuildInfo.ProductName} diagnostic log ({SystemName})";

    private static string SystemName => OperatingSystem.IsMacOS( ) ? "macOS" : "Windows";

    public WindowsLogStatus Status => ( WindowsLogStatus ) Volatile.Read( ref _status );

    public event Action? StatusChanged;

    /// <summary>Record an event name and bounded diagnostic fields. Callers supply metadata, never user content or paths.</summary>
    public void Record( LogLevel level, string name, string detail = "" )
    {
        var entry = new LogEntry( _time.GetUtcNow( ), level, SingleLine( name ), SingleLine( detail ) );
        if ( !_entries.Writer.TryWrite( entry ) && !_writer.IsCompleted )
        {
            Interlocked.Increment( ref _dropped );
        }
    }

    public void Dispose( )
    {
        if ( Interlocked.Exchange( ref _disposed, 1 ) == 0 )
        {
            _entries.Writer.TryComplete( );
            try
            {
                ShutdownWait.For( _writer, TimeSpan.FromSeconds( 2 ) );
            }
            catch ( TimeoutException )
            {
                Console.Error.WriteLine( "The diagnostic log did not finish within the shutdown deadline." );
            }
        }
    }

    private async Task WriteAsync( AppPaths paths, WindowsLogHost host, string? configPath )
    {
        try
        {
            var loaded = new ConfigurationStore( paths, configPath ).Load( );
            var policy = loaded.Config.Logging;
            if ( loaded.ReadPath is null && loaded.HasFileError || loaded.Issues.Any( issue => issue.Error == SettingsError.InvalidValue &&
                     issue.Key is "logging" or "logging.minimumLevel" or "logging.fileEnabled" ) )
            {
                PublishStatus( WindowsLogStatus.Unavailable );

                return;
            }

            if ( !policy.FileEnabled || policy.MinimumLevel == LogLevel.None )
            {
                PublishStatus( WindowsLogStatus.Disabled );

                return;
            }

            using var files = WindowsLogFiles.Open( DirectoryFor( paths ), _time );
            files.Write( Encoding.UTF8.GetBytes( Heading( host ) + Environment.NewLine ) );
            PublishStatus( WindowsLogStatus.Writing );
            await foreach ( var entry in _entries.Reader.ReadAllAsync( ).ConfigureAwait( false ) )
            {
                if ( entry.Level < policy.MinimumLevel )
                {
                    continue;
                }

                if ( files.Write( Format( entry ) ) )
                {
                    PublishStatus( WindowsLogStatus.Writing );
                }
                else
                {
                    Interlocked.Increment( ref _dropped );
                    PublishStatus( WindowsLogStatus.RotationBlocked );
                }
            }

            ReportDrops( files );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            PublishStatus( WindowsLogStatus.Unavailable );
            Console.Error.WriteLine( $"Diagnostic log unavailable: {error.GetType( ).Name}" );
        }
        finally
        {
            _entries.Writer.TryComplete( );
        }
    }

    private void PublishStatus( WindowsLogStatus status )
    {
        if ( Interlocked.Exchange( ref _status, ( int ) status ) != ( int ) status )
        {
            StatusChanged?.Invoke( );
        }
    }

    private void ReportDrops( WindowsLogFiles files )
    {
        var dropped = Interlocked.Read( ref _dropped );
        if ( dropped > 0 )
        {
            var detail = dropped.ToString( CultureInfo.InvariantCulture );
            var summary = Format( new( _time.GetUtcNow( ), LogLevel.Warning, "log.dropped", detail ) );
            if ( files.Write( summary ) )
            {
                PublishStatus( WindowsLogStatus.Writing );
            }
            else
            {
                try
                {
                    files.WriteDropSummary( summary );
                }
                catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
                {
                    Console.Error.WriteLine( $"Could not save the count of {detail} dropped log entries." );
                    throw;
                }
            }
        }
    }

    private static byte[] Format( LogEntry entry ) => Encoding.UTF8.GetBytes(
        string.Create( CultureInfo.InvariantCulture, $"{entry.Time:O}\t{entry.Level}\t{entry.Name}\t{entry.Detail}{Environment.NewLine}" ) );

    private static string SingleLine( string text ) => text[..Math.Min( text.Length, 256 )]
        .Replace( '\r', ' ' ).Replace( '\n', ' ' ).Replace( '\t', ' ' );

    private sealed record LogEntry( DateTimeOffset Time, LogLevel Level, string Name, string Detail );
}
