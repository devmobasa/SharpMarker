using Microsoft.Extensions.Logging;
using SharpMarker.App.Logging;

namespace SharpMarker.App.Tests;

/// <summary>The file log during a long run: it rotates as it grows, and a line logged after the provider closed is dropped.</summary>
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
}
