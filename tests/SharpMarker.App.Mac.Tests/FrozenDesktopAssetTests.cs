using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;
using SkiaSharp;

namespace SharpMarker.App.Mac.Tests;

public sealed class FrozenDesktopAssetTests
{
    [AvaloniaFact]
    public void TilesRemainReadableAfterConsumptionAndSwitchAndAreReleasedTogether( )
    {
        using var session = new PreviewSession( new PreviewSessionServices { Time = new ReadinessTestTime( ) } );
        session.Resize( FrozenDesktopTests.CanvasSize, 1 );
        var outcome = session.Controller.Execute( CommandNames.ToggleFreeze );
        var request = Assert.Single( outcome.Effects.OfType<CaptureBackground>( ) );
        var first = new AssetId( new string( 'a', AssetHashCharacters ) );
        var other = new AssetId( new string( 'b', AssetHashCharacters ) );
        var area = new Rect2( 0, 0, 320, 240 );
        var background = new FrozenBackground( first, true ) { Tiles = [new( "first", first, true, area ), new( "second", other, true, area )] };
        var primary = new RasterPixels( 8, 6, FakeMacCaptureBackend.Pixels( ).Frame!.Bgra.AsMemory( ) );
        var blue = BluePixels( );
        using var result = OperationCompletion.Of( new FrozenCaptured( request.Scene, background, ReadOnlyMemory<byte>.Empty, primary )
        {
            TilePixels = [new( first, primary ), new( other, blue )]
        } );
        session.Handle( new Completed( session.Now, request.Operation, result ) );
        session.Render( );
        Assert.Equal( SKColors.Red, session.Target!.GetPixel( 160, 320 ) );

        session.Apply( session.Controller.ResizeViewport( FrozenDesktopTests.CanvasSize, arrived: new( "second", area ) ) );
        session.Render( );
        Assert.Equal( SKColors.Blue, session.Target.GetPixel( 160, 320 ) );
        session.Apply( session.Controller.ResizeViewport( FrozenDesktopTests.CanvasSize, arrived: new( "first", area ) ) );
        session.Render( );
        Assert.Equal( SKColors.Red, session.Target.GetPixel( 160, 320 ) );

        session.Suspend( );
        Assert.False( session.HoldsImage( other ) );
        Assert.False( session.HoldsImage( first ) );
    }

    [AvaloniaFact]
    public async Task SaveAndRecoveryRetainTheRedactionAndHistoryWithoutDesktopAssets( )
    {
        using var files = new ExportTestDirectory( );
        using var directory = new PreviewTemporaryDirectory( );
        using var session = ScreenCaptureTests.Session( new( ), files );
        session.Resize( FrozenDesktopTests.CanvasSize, 1 );
        FrozenDesktopTests.DrawRedaction( session );
        await session.CaptureWork;
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        var drawing = session.Snapshot;
        var path = directory.File( "Drawing.wayscriber" );
        using ( var store = new SessionStore( path ) )
        {
            using var saved = store.Save( drawing, 0, session.ImageAssets ).Value;
            Assert.NotNull( saved );
            Assert.Empty( saved.RetainedAssets );
        }

        using var reopened = new SessionStore( path );
        var loaded = reopened.Load( );
        using var restored = loaded.Value;
        Assert.True( loaded.Success );
        Assert.NotNull( restored );
        Assert.Empty( restored.Session.Document.Assets );
        Assert.Equal( drawing.Document.Active.Shapes, restored.Session.Document.Active.Shapes );
        Assert.Single( restored.Session.Histories[drawing.Document.ActiveScene].Undo );
    }

    private static RasterPixels BluePixels( )
    {
        using var bitmap = new SKBitmap( 8, 6, SKColorType.Bgra8888, SKAlphaType.Premul );
        bitmap.Erase( SKColors.Blue );

        return new( bitmap.Width, bitmap.Height, bitmap.GetPixelSpan( ).ToArray( ) );
    }

    private const int AssetHashCharacters = 64;
}
