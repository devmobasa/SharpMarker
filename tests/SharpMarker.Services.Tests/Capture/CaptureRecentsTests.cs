using SharpMarker.Config;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

public sealed class CaptureRecentsTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory( "sm-recent-captures-" );

    [Fact]
    public void ANewReaderListsSavedCapturesNewestFirstAndSkipsMissingFiles( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var older = Path.Combine( _folder.FullName, "older.png" );
        var latest = Path.Combine( _folder.FullName, "latest.jpg" );
        var missing = Path.Combine( _folder.FullName, "missing.png" );
        File.WriteAllBytes( older, [1] );
        File.WriteAllBytes( latest, [2] );
        var now = DateTimeOffset.UnixEpoch;
        var history = new CaptureRecents( paths );

        history.Record( new( now.AddMinutes( 2 ), latest, true, App: "Editor", Window: "Notes" ) );
        history.Record( new( now, older, false ) );
        history.Record( new( now.AddMinutes( 3 ), missing, false ) );
        var recent = new CaptureRecents( paths ).Read( );

        Assert.Collection( recent,
            capture => Assert.Equal( new( now.AddMinutes( 2 ), latest, true, App: "Editor", Window: "Notes" ), capture ),
            capture => Assert.Equal( new( now, older, false ), capture ) );
    }

    [Fact]
    public void SimultaneousWritersKeepBothCaptures( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var first = Path.Combine( _folder.FullName, "first.png" );
        var second = Path.Combine( _folder.FullName, "second.png" );
        File.WriteAllBytes( first, [1] );
        File.WriteAllBytes( second, [2] );
        var now = DateTimeOffset.UnixEpoch;

        Parallel.Invoke(
            ( ) => new CaptureRecents( paths ).Record( new( now, first, false ) ),
            ( ) => new CaptureRecents( paths ).Record( new( now.AddSeconds( 1 ), second, true ) ) );

        Assert.Equal( [second, first], new CaptureRecents( paths ).Read( ).Select( capture => capture.Path ) );
    }

    public void Dispose( ) => _folder.Delete( recursive: true );
}
