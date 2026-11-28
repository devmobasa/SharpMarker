using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class CanvasExportTests
{
    [Theory]
    [InlineData( "/home/alice/Pictures", "/Users/test/Pictures/wayscriber" )]
    [InlineData( "/home", "/Users/test/Pictures/wayscriber" )]
    [InlineData( "/run/user/1000/captures", "/Users/test/Pictures/wayscriber" )]
    [InlineData( "/mnt/photos", "/Users/test/Pictures/wayscriber" )]
    [InlineData( "$XDG_PICTURES_DIR/ink", "/Users/test/Pictures/wayscriber" )]
    [InlineData( "${HOME}/Pictures", "/Users/test/Pictures/wayscriber" )]
    [InlineData( "~/Pictures/Ink", "/Users/test/Pictures/Ink" )]
    [InlineData( "~/$XDG_PICTURES_DIR", "/Users/test/Pictures/wayscriber" )]
    [InlineData( "/Volumes/Photos/Ink", "/Volumes/Photos/Ink" )]
    [InlineData( "relative", "/Users/test/Pictures/wayscriber" )]
    public void CaptureDirectoryUsesMacHomeAndKeepsExplicitMacPaths( string configured, string expected )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "These are POSIX paths." );
        Assert.Equal( expected, PreviewExportService.ResolveDirectory( configured, "/Users/test" ) );
    }

    [Theory]
    [InlineData( @"C:\Export\Ink", @"C:\Export\Ink" )]
    [InlineData( @"\\server\share\Export", @"\\server\share\Export" )]
    [InlineData( @"~\Pictures\Ink", @"C:\Users\test\Pictures\Ink" )]
    [InlineData( @"~/Pictures/Ink", @"C:\Users\test\Pictures\Ink" )]
    [InlineData( @"%SystemDrive%\Ink", @"%SystemDrive%\Ink" )]
    [InlineData( "/home/alice/Pictures", @"C:\Users\test\Pictures\wayscriber" )]
    public void CaptureDirectoryUsesWindowsHomeAndKeepsExplicitWindowsPaths( string configured, string expected )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "These are Windows paths." );
        Assert.Equal( Environment.ExpandEnvironmentVariables( expected ), PreviewExportService.ResolveDirectory( configured, @"C:\Users\test" ) );
    }

    [Fact]
    public void WindowsHomePrefixAlsoWorksWhenSuppliedByAVariable( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "These are Windows paths." );
        var outer = "WAYSCRIBER_CAPTURE_TEST_" + Guid.NewGuid( ).ToString( "N" );
        var inner = outer + "_NESTED";
        const string Home = @"C:\Users\test";
        try
        {
            Environment.SetEnvironmentVariable( outer, $@"~\Pictures\%{inner}%" );
            Environment.SetEnvironmentVariable( inner, "expanded" );
            Assert.Equal( $@"{Home}\Pictures\%{inner}%", PreviewExportService.ResolveDirectory( $"%{outer}%", Home ) );
        }
        finally
        {
            Environment.SetEnvironmentVariable( outer, null );
            Environment.SetEnvironmentVariable( inner, null );
        }
    }

    [Theory]
    [InlineData( "clipboard", false, false, true )]
    [InlineData( "file", true, true, false )]
    [InlineData( "default", false, true, false )]
    [InlineData( "default", true, true, true )]
    [InlineData( "both", false, true, true )]
    public async Task DeliveryHonorsEachSinkAndConfiguredCopy( string sink, bool configuredCopy, bool saves, bool copies )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var service = new PreviewExportService( clipboard );
        var config = files.Config with { CopyToClipboard = configuredCopy, Format = "jpeg", ExitAfterCapture = true };
        using var result = await service.DeliverAsync( Png( ), sink, config, new( "Page", "Board", "Page" ), CancellationToken.None );
        Assert.Null( result.Failure );
        Assert.True( result.TryGetValue( out var message ) );
        Assert.False( message.Exit );
        Assert.Equal( saves, message.SavedPath is not null );
        Assert.Equal( copies, clipboard.Bytes is not null );
        Assert.Equal( saves ? 1 : 0, Directory.GetFiles( files.Path ).Length );
        if ( message.SavedPath is { } path )
        {
            Assert.EndsWith( "Page.png", path, StringComparison.Ordinal );
            Assert.Equal( Png( ), File.ReadAllBytes( path ) );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task BothAttemptsTheOtherSinkAfterFailure( bool failClipboard )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard { Fail = failClipboard };
        var config = failClipboard ? files.Config : files.Config with { ScreenshotDirectory = Path.Combine( files.Path, "blocked", "child" ) };
        if ( !failClipboard )
        {
            File.WriteAllText( Path.Combine( files.Path, "blocked" ), "not a directory" );
        }

        using var result = await new PreviewExportService( clipboard )
            .DeliverAsync( Png( ), "both", config, new( "Page", "Board", "Page" ), CancellationToken.None );
        Assert.NotNull( result.Failure );
        Assert.Equal( !failClipboard, clipboard.Bytes is not null );
        Assert.Equal( failClipboard, File.Exists( Path.Combine( files.Path, "Page.png" ) ) );
        Assert.Contains( failClipboard ? "Page.png" : "copied", result.Describe( UiText.English ), StringComparison.OrdinalIgnoreCase );
    }

    [Fact]
    public async Task InvalidSavePathStillAttemptsTheClipboard( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var config = files.Config with { ScreenshotDirectory = Path.Combine( files.Path, "invalid\0path" ) };
        using var result = await new PreviewExportService( clipboard )
            .DeliverAsync( Png( ), "both", config, new( "Page" ), CancellationToken.None );
        Assert.NotNull( result.Failure );
        Assert.NotNull( clipboard.Bytes );
    }

    [Fact]
    public async Task CanceledDeliveryHasNoSideEffectsAndNamesNeverOverwrite( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var service = new PreviewExportService( clipboard );
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( async ( ) =>
            await service.DeliverAsync( Png( ), "both", files.Config, new( "Page", "Board", "Page" ), stop.Token ) );
        Assert.Empty( Directory.GetFiles( files.Path ) );
        Assert.Null( clipboard.Bytes );

        using var first = await service.DeliverAsync( Png( ), "file", files.Config, new( "Page", "Board", "Page" ), CancellationToken.None );
        using var second = await service.DeliverAsync( Png( ), "file", files.Config, new( "Page", "Board", "Page" ), CancellationToken.None );
        Assert.Null( first.Failure );
        Assert.Null( second.Failure );
        Assert.Equal( 2, Directory.GetFiles( files.Path ).Length );
    }

    [Fact]
    public async Task WindowsExportPublishesToAUserPathThatSettingsStorageRejects( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This exercises the Windows export writer." );
        using var files = new ExportTestDirectory( );
        var directory = @"\\?\" + files.Path;
        Assert.Throws<IOException>( ( ) => NativeFiles.Exists( directory ) );

        var original = Path.Combine( files.Path, "Page.png" );
        File.WriteAllBytes( original, [1] );
        var oldTemporary = Path.Combine( files.Path, ".capture.tmp-" + Guid.NewGuid( ).ToString( "N" ) );
        File.WriteAllBytes( oldTemporary, [2] );
        File.SetLastWriteTimeUtc( oldTemporary, DateTime.UtcNow.AddDays( -2 ) );

        var png = Png( );
        using var result = await new PreviewExportService( new ExportTestClipboard( ) ).DeliverAsync( png, "file",
            files.Config with { ScreenshotDirectory = directory }, new( "Page", "Board", "Page" ), TestContext.Current.CancellationToken );

        Assert.Null( result.Failure );
        Assert.True( result.TryGetValue( out var message ) );
        Assert.Equal( "Page_1.png", Path.GetFileName( message.SavedPath ) );
        Assert.Equal( png, File.ReadAllBytes( message.SavedPath! ) );
        Assert.Equal( new byte[] { 1 }, File.ReadAllBytes( original ) );
        Assert.False( File.Exists( oldTemporary ) );
        Assert.Equal( 2, Directory.GetFiles( files.Path ).Length );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CanvasSaveUsesConfiguredDestinationWithoutRequestingDesktopPixels( bool copy )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( imageClipboard: clipboard );
        var directory = Path.Combine( files.Path, "Ink" );
        var capture = files.Config with { ScreenshotDirectory = directory, FilenameTemplate = "notes-{board}-{page}", CopyToClipboard = copy };
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = capture } } );
        session.Resize( new( 400, 300 ), 1 );
        session.AddTestScene( );
        session.CaptureTargetRequested = ( ) => throw new InvalidOperationException( "Transparent export requested desktop pixels." );

        session.Execute( CommandNames.SaveCanvasPng );
        await session.CaptureWork;

        var path = Path.Combine( directory, "notes-Transparent-Page 1.png" );
        Assert.Equal( path, Assert.Single( Directory.GetFiles( directory ) ) );
        var bytes = File.ReadAllBytes( path );
        using var bitmap = SKBitmap.Decode( bytes );
        Assert.Equal( 0, bitmap.GetPixel( 0, 0 ).Alpha );
        Assert.True( bitmap.GetPixel( 160, 160 ).Alpha > 0 );
        Assert.Equal( copy ? bytes : null, clipboard.Bytes );
    }

    [Theory]
    [InlineData( "Draft:1 / Final?", "Draft_1 _ Final_" )]
    [InlineData( "CON.still", "_CON.still" )]
    [InlineData( "Lpt²", "_Lpt²" )]
    public void WindowsCaptureFilenameUsesOrdinaryFileNames( string scene, string expected )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "These are Windows filename rules." );
        Assert.Equal( expected, CaptureFilename.Format( "{scene}", new( scene ), DateTimeOffset.Now ) );
    }

    [AvaloniaFact]
    public async Task PreparationUsesCommittedSnapshotRetinaGeometryAndRejectsDesktopAcquisition( )
    {
        using var session = new PreviewSession( );
        session.Resize( new( 400, 300 ), 2 );
        session.AddTestScene( );
        var snapshot = session.Snapshot;
        var viewport = session.Controller.State.Viewport;
        var colors = session.Controller.ExportColors;
        var service = new PreviewExportService( new ExportTestClipboard( ) );
        var prepared = await service.PrepareAsync( snapshot, snapshot.Document.ActiveScene, viewport, 2, false, true, colors, CancellationToken.None );
        var image = Assert.IsType<ReviewImage>( prepared.Value );
        Assert.Equal( 800, image.Width );
        Assert.Equal( 600, image.Height );
        using var bitmap = SKBitmap.Decode( image.Png.ToArray( ) );
        Assert.Equal( 0, bitmap.GetPixel( 0, 0 ).Alpha );
        Assert.True( bitmap.GetPixel( 320, 320 ).Alpha > 0 );
        var annotated = await service.PrepareAsync( snapshot, snapshot.Document.ActiveScene, viewport, 2, true, true, colors, CancellationToken.None );
        var failure = Assert.IsType<ExportPreparationFailure>( annotated.Value );
        Assert.NotNull( failure.Notice );
        Assert.Same( snapshot, session.Snapshot );
    }

    /// <summary>A direct export decodes its PNG and makes no preview; only the review card's preparation draws one.</summary>
    [AvaloniaFact]
    public async Task OnlyTheReviewPreparationDrawsAPreview( )
    {
        using var session = new PreviewSession( );
        session.Resize( new( 400, 300 ), 2 );
        session.AddTestScene( );
        var snapshot = session.Snapshot;
        var viewport = session.Controller.State.Viewport;
        var colors = session.Controller.ExportColors;
        var service = new PreviewExportService( new ExportTestClipboard( ) );

        var direct = await service.PrepareAsync( snapshot, snapshot.Document.ActiveScene, viewport, 2, false, true, colors, CancellationToken.None );
        var review = await service.PrepareAsync( snapshot, snapshot.Document.ActiveScene, viewport, 2, false, true, colors, CancellationToken.None,
            preview: true );

        var delivered = Assert.IsType<ReviewImage>( direct.Value );
        var reviewed = Assert.IsType<ReviewImage>( review.Value );
        Assert.True( delivered.Preview.IsEmpty );
        Assert.False( reviewed.Preview.IsEmpty );
        Assert.Equal( reviewed.Png.ToArray( ), delivered.Png.ToArray( ) );
    }

    internal static byte[] Png( )
    {
        using var bitmap = new SKBitmap( 8, 6 );
        bitmap.Erase( SKColors.Red );
        using var data = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return data.ToArray( );
    }
}

internal sealed class ExportTestClipboard : IPreviewImageClipboard
{
    internal byte[]? Bytes { get; private set; }

    internal bool Fail { get; init; }

    public Task WritePngAsync( ReadOnlyMemory<byte> png, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( Fail )
        {
            throw new InvalidOperationException( "Clipboard test failure" );
        }

        Bytes = png.ToArray( );

        return Task.CompletedTask;
    }
}

internal sealed class ExportTestDirectory : IDisposable
{
    internal string Path { get; } = System.IO.Path.Combine( System.IO.Path.GetTempPath( ), "sharpmarker-a1-" + Guid.NewGuid( ) );

    internal CaptureConfig Config => new( ) { ScreenshotDirectory = Path, FilenameTemplate = "{page}", CopyToClipboard = false };

    internal ExportTestDirectory( ) => Directory.CreateDirectory( Path );

    public void Dispose( ) => Directory.Delete( Path, recursive: true );
}
