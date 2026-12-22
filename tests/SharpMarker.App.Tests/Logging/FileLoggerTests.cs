using Microsoft.Extensions.Logging;
using SharpMarker.App.Logging;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// The file log during a long run: it rotates as it grows, a file that cannot be written is tried again later, and a line logged after the
/// provider closed is dropped.
/// </summary>
public sealed class FileLoggerTests : IDisposable
{
    private const long RotateBytes = 5 * 1024 * 1024;

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-file-log-" );

    private string LogPath => Path.Combine( _root.FullName, "overlay.log" );

    public void Dispose( ) => _root.Delete( true );

    /// <summary>A daemon runs for weeks with Debug logging; its file was rotated only when the daemon started.</summary>
    [Fact]
    public void ALogThatGrowsPastItsLimitWhileRunningIsRotated( )
    {
        var line = new string( 'x', 64 * 1024 );
        using ( var logs = new FileLoggerProvider( LogPath, LogLevel.Information, TimeProvider.System ) )
        {
            var logger = logs.CreateLogger( "test" );
            for ( var written = 0L; written <= RotateBytes; written += line.Length )
            {
                logger.LogInformation( "{Line}", line );
            }

            logger.LogInformation( "After the rotation" );
        }

        Assert.InRange( new FileInfo( LogPath + ".1" ).Length, RotateBytes, RotateBytes + 2 * line.Length );
        Assert.InRange( new FileInfo( LogPath ).Length, 1, 2 * line.Length );
        Assert.Contains( "After the rotation", File.ReadAllText( LogPath ) );
    }

    /// <summary>Untracked tasks, such as an update check or a recorder discard, can log after the application disposed its logging.</summary>
    [Fact]
    public void ALineLoggedAfterTheProviderClosedIsDropped( )
    {
        var logs = new FileLoggerProvider( LogPath, LogLevel.Information, TimeProvider.System );
        var logger = logs.CreateLogger( "test" );
        logger.LogInformation( "Before closing" );
        logs.Dispose( );

        logger.LogError( "After closing" );
        logs.Dispose( );

        var text = File.ReadAllText( LogPath );
        Assert.Contains( "Before closing", text );
        Assert.DoesNotContain( "After closing", text );
    }

    /// <summary>One full disk ended the file log until the next start. A directory at the log's path stands in for a file that cannot be opened.</summary>
    [Fact]
    public void ALogThatCannotBeOpenedIsTriedAgainAfterAMinuteAndCountsWhatItLost( )
    {
        var clock = ManualTimeProvider.Still( );
        Directory.CreateDirectory( LogPath );
        using ( var logs = new FileLoggerProvider( LogPath, LogLevel.Information, clock ) )
        {
            var logger = logs.CreateLogger( "test" );
            logger.LogInformation( "Lost at the start" );
            logger.LogDebug( "Below the level" );
            Directory.Delete( LogPath );

            clock.Advance( TimeSpan.FromSeconds( 59 ) );
            logger.LogInformation( "Lost before the next try" );
            Assert.False( File.Exists( LogPath ) );

            clock.Advance( TimeSpan.FromSeconds( 1 ) );
            logger.LogInformation( "Written again" );
            logger.LogInformation( "And after it" );
        }

        var lines = File.ReadAllLines( LogPath );
        Assert.Equal( 3, lines.Length );
        Assert.EndsWith( "Log entries lost while the file could not be written: 2", lines[0], StringComparison.Ordinal );
        Assert.EndsWith( "Written again", lines[1], StringComparison.Ordinal );
        Assert.EndsWith( "And after it", lines[2], StringComparison.Ordinal );
    }

    /// <summary>A directory in the way of the rotated file makes the rotation fail while the log is in use.</summary>
    [Fact]
    public void AFailedRotationStopsTheLogOnlyUntilTheNextTry( )
    {
        var clock = ManualTimeProvider.Still( );
        var blocked = LogPath + ".1";
        Directory.CreateDirectory( blocked );
        using ( var logs = new FileLoggerProvider( LogPath, LogLevel.Information, clock ) )
        {
            var logger = logs.CreateLogger( "test" );
            logger.LogInformation( "{Line}", new string( 'x', ( int ) RotateBytes ) );
            logger.LogInformation( "Lost" );

            clock.Advance( TimeSpan.FromMinutes( 1 ) );
            logger.LogInformation( "Lost as well" );
            Directory.Delete( blocked );

            clock.Advance( TimeSpan.FromMinutes( 1 ) );
            logger.LogInformation( "Written again" );
        }

        var lines = File.ReadAllLines( LogPath );
        Assert.Equal( 2, lines.Length );
        Assert.EndsWith( "could not be written: 2", lines[0], StringComparison.Ordinal );
        Assert.EndsWith( "Written again", lines[1], StringComparison.Ordinal );
        Assert.True( new FileInfo( blocked ).Length > RotateBytes );
    }

    [Fact]
    public void ALogTheUserChoseMustOpen( )
    {
        Directory.CreateDirectory( LogPath );

        Assert.Throws<UnauthorizedAccessException>( ( ) =>
            new FileLoggerProvider( LogPath, LogLevel.Information, TimeProvider.System, required: true ) );
    }
}
