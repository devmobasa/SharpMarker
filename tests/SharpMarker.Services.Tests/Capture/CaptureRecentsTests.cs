using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

public sealed class CaptureRecentsTests : IDisposable
{
    private const string ExternalExportDirectory = "WAYSCRIBER_TEST_EXPORT_DIRECTORY";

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

    [Fact]
    public void AReplacementAtTheSamePathIsNeitherOfferedNorCopied( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var capture = Path.Combine( _folder.FullName, "capture.png" );
        var other = Path.Combine( _folder.FullName, "unrelated.png" );
        File.WriteAllBytes( capture, [1] );
        File.WriteAllBytes( other, [2] );
        new CaptureRecents( paths ).Record( new( DateTimeOffset.UnixEpoch, capture, false ) );

        File.Move( other, capture, overwrite: true );
        var restarted = new CaptureRecents( paths );

        Assert.Empty( restarted.Read( ) );
        Assert.Null( restarted.ReadExisting( capture ) );
        Assert.Throws<FileNotFoundException>( ( ) => restarted.ReadImage( capture ) );
    }

    [Fact]
    public void AnAbsolutePathAloneDoesNotRegisterAnImage( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var path = Path.Combine( _folder.FullName, "unrelated.png" );
        File.WriteAllBytes( path, [1] );
        var history = JsonSerializer.Serialize( new { captures = new[] { new { path } } } );
        File.WriteAllText( paths.CaptureRecents, history );

        var restarted = new CaptureRecents( paths );

        Assert.Empty( restarted.Read( ) );
    }

    [Fact]
    public void TheRecordedRootMustStillMatch( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var screenshot = Path.Combine( _folder.FullName, "screenshot.png" );
        File.WriteAllBytes( screenshot, [1] );
        new CaptureRecents( paths ).Record( new( DateTimeOffset.UnixEpoch, screenshot, false ) );
        var history = JsonNode.Parse( File.ReadAllText( paths.CaptureRecents ) )!;
        history["captures"]![0]!["root"] = Path.Combine( _folder.FullName, "different" );
        File.WriteAllText( paths.CaptureRecents, history.ToJsonString( ) );

        var restarted = new CaptureRecents( paths );

        Assert.Empty( restarted.Read( ) );
        Assert.Throws<FileNotFoundException>( ( ) => restarted.ReadImage( screenshot ) );
    }

    [Fact]
    public void ScreenshotsFromAnEarlierDestinationRemainAvailable( )
    {
        var paths = AppPaths.ForProfile( _folder.FullName );
        var earlier = Directory.CreateDirectory( Path.Combine( _folder.FullName, "previous" ) );
        var current = Directory.CreateDirectory( Path.Combine( _folder.FullName, "current" ) );
        var first = Path.Combine( earlier.FullName, "screenshot.png" );
        var second = Path.Combine( current.FullName, "screenshot.png" );
        File.WriteAllBytes( first, [1] );
        File.WriteAllBytes( second, [2] );
        new CaptureRecents( paths ).Record( new( DateTimeOffset.UnixEpoch, first, false ) );
        new CaptureRecents( paths ).Record( new( DateTimeOffset.UnixEpoch.AddMinutes( 1 ), second, false ) );

        var restarted = new CaptureRecents( paths );
        var entries = restarted.Read( );

        Assert.Equal( [second, first], entries.Select( capture => capture.Path ) );
        Assert.Equal( [1], restarted.ReadImage( first ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Windows" )]
    public void WindowsListsAndReadsAScreenshotSavedOutsideProfileStorage( bool externalVolume )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test checks Windows export paths." );

        var root = externalVolume ? Environment.GetEnvironmentVariable( ExternalExportDirectory ) : $@"\\?\{_folder.FullName}";
        Assert.SkipUnless( !string.IsNullOrWhiteSpace( root ), $"Set {ExternalExportDirectory} to a writable export path outside fixed local NTFS." );
        Assert.True( Directory.Exists( root ) );
        var directory = Directory.CreateDirectory( Path.Combine( root, $"capture-{Guid.NewGuid( ):N}" ) );
        try
        {
            var paths = AppPaths.ForProfile( _folder.FullName );
            var now = DateTimeOffset.UnixEpoch;
            var saved = new CaptureFileSaver( ).Save( directory.FullName, "shot", new( "Board" ), "png", [1, 2], now,
                TestContext.Current.CancellationToken, directoryResolved: true );
            var image = Assert.IsType<CaptureFileResult.Published>( saved ).Path;
            Assert.Throws<IOException>( ( ) => NativeFiles.Identity( image ) );

            new CaptureRecents( paths ).Record( new( now, image, false ) );
            var restarted = new CaptureRecents( paths );

            Assert.Equal( image, Assert.Single( restarted.Read( ) ).Path );
            Assert.Equal( image, restarted.ReadExisting( image )?.Path );
            Assert.Equal( [1, 2], restarted.ReadImage( image ) );

            var replacement = Path.Combine( directory.FullName, "replacement.png" );
            File.WriteAllBytes( replacement, [3, 4] );
            File.Move( replacement, image, overwrite: true );

            Assert.Empty( restarted.Read( ) );
            Assert.Throws<FileNotFoundException>( ( ) => restarted.ReadImage( image ) );
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }

    public void Dispose( ) => _folder.Delete( recursive: true );
}
