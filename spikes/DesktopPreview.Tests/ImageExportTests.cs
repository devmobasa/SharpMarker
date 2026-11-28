using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ImageExportTests
{
    [AvaloniaFact]
    public async Task ToolbarAndControlsExportsIncludeImportedScenePixels( )
    {
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( imageClipboard: clipboard );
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
