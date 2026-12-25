using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class ImageExportTests
{
    [Fact]
    public async Task ARecentNativeScreenshotCanBeCopiedFromItsSavedFile( )
    {
        using var folder = PreviewTemporaryDirectory.ForExports( );
        var recents = new CaptureRecents( AppPaths.ForProfile( folder.File( "profile" ) ) );
        var clipboard = new ExportTestClipboard( );
        var exports = new PreviewExportService( clipboard, home: folder.Root, recents: recents );
        var config = new CaptureConfig { ScreenshotDirectory = folder.Root };
        var pixels = new RasterPixels( 1, 1, new byte[] { 0, 0, 255, 255 } );
        var png = Assert.IsType<byte[]>( CapturePixels.Png( pixels ) );

        await exports.DeliverCaptureAsync( png, png, "file", config, new( "Capture" ), TestContext.Current.CancellationToken, drawings: true );
        var entry = Assert.Single( recents.Read( ) );
        await exports.CopyRecentScreenshotAsync( entry.Path );

        Assert.Equal( folder.Root, Path.GetDirectoryName( entry.Path ) );
        Assert.True( entry.Drawings );
        Assert.Equal( png, clipboard.Bytes );
    }

    [AvaloniaFact]
    public async Task ToolbarAndControlsExportsIncludeImportedScenePixels( )
    {
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices { ImageClipboard = clipboard } );
        session.Resize( new( 320, 240 ), 1 );
        ImageFeatureTests.ImportScene( session );
        var request = Assert.IsType<ExportCanvas>( Assert.Single( session.Controller.Execute( CommandNames.CopyCanvasPng ).Effects ) );

        await session.RunCanvasEffect( request );

        Assert.NotNull( clipboard.Bytes );
        using var toolbar = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( SKColors.Red, toolbar.GetPixel( 160, 120 ) );
        using var retained = session.CaptureAssets( session.Snapshot );
        var bytes = PreviewDrawingFiles.RenderPng( session.Snapshot, session.Controller.State.Viewport, 1,
            id => retained.Read( id, CancellationToken.None ) );
        using var controls = SKBitmap.Decode( bytes );
        Assert.Equal( SKColors.Red, controls.GetPixel( 160, 120 ) );
    }
}
