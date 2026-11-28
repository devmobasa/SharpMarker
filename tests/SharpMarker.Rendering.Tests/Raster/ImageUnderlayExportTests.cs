using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ImageUnderlayExportTests
{
    [Fact]
    public void AFrozenDesktopUnderlayAlsoFillsTheVisibleSourceAfterTranslation( )
    {
        var asset = new AssetId( new string( 'f', 64 ) );
        var png = ScenePngBuilder.Image( 40, 20, PngColor.Rgba, ( _, _ ) => SKColors.Transparent );
        var scene = Scene.Create( "Desktop", new TransparentBackground( ) );
        var view = new Viewport( new( 100, 80 ) ) { Offset = new( 580, 380 ), Frozen = new( asset, true ) };

        var bytes = DocumentRaster.Render( scene, Backdrop.Live, view, 100, 80, _ => png,
            _ => null, ComposerTests.Font( ), stop: TestContext.Current.CancellationToken );

        using var pixels = SKBitmap.Decode( bytes );

        Assert.True( pixels.Pixels.All( pixel => pixel == SKColors.Black ), "The frozen desktop's black underlay must fill the visible source" );
    }

    [Theory]
    [InlineData( false, 600, 400, true )]
    [InlineData( true, 600, 400, true )]
    [InlineData( false, -600, -400, true )]
    [InlineData( true, -600, -400, true )]
    [InlineData( false, 600, 400, false )]
    public void OffOriginImageExportsRetainTheUnderlayAcrossTheVisibleSource( bool redacted, int x, int y, bool decoded )
    {
        var asset = new AssetId( new string( 'e', 64 ) );
        var png = ScenePngBuilder.Image( 40, 20, PngColor.Rgba, ( _, _ ) => SKColors.Transparent );
        var background = new ImageBackground( asset ) { Frame = decoded ? new( 0, 0, 1280, 800 ) : new( 0, 0, 40, 20 ) };
        var white = ComposerTests.Box( x, y, new( 255, 255, 255 ) );
        var cover = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( x + 10, y + 10 ), 0 ),
            Style = white.Style,
            Area = new( RedactionAreaKind.Rectangle, new( 20, 15 ) ),
            Mode = RedactionMode.BlackOut
        };

        var scene = Scene.Create( "Transparent image", background ) with { Shapes = redacted ? [white, cover] : [white] };
        var backdrop = Backdrop.Of( BoardLook.Solid( new( 12, 13, 16 ) ), background );
        var view = new Viewport( new( 100, 80 ) ) { Offset = new( x - 20, y - 20 ) };

        var bytes = DocumentRaster.Render( scene, backdrop, view, 200, 160, _ => decoded ? png : null,
            _ => null, ComposerTests.Font( ), stop: TestContext.Current.CancellationToken );

        using var pixels = SKBitmap.Decode( bytes );

        foreach ( var point in new[] { new SKPointI( 5, 5 ), new( 194, 5 ), new( 5, 154 ), new( 194, 154 ) } )
        {
            Assert.Equal( new SKColor( 12, 13, 16 ), pixels.GetPixel( point.X, point.Y ) );
        }

        Assert.Equal( SKColors.White, pixels.GetPixel( 120, 100 ) );
        if ( redacted )
        {
            Assert.Equal( SKColors.Black, pixels.GetPixel( 80, 70 ) );
        }
    }

    /// <summary>
    /// A frozen desktop stands on its own monitor's part of a shared canvas, so a monitor away from the anchor shows its own desktop, also
    /// magnified, where it was.
    /// </summary>
    [Theory]
    [InlineData( 1, 0, 10, 10, 255, 0 )]
    [InlineData( 1, 0, 90, 10, 0, 255 )]
    [InlineData( 2, -100, 10, 10, 0, 255 )]
    public void AFrozenDesktopOnAnotherMonitorShowsWhereItWas( float zoom, float pan, int x, int y, byte red, byte green )
    {
        var asset = new AssetId( new string( 'f', 64 ) );
        var png = ScenePngBuilder.Image( 100, 80, PngColor.Rgba, ( column, _ ) => column < 50 ? SKColors.Red : SKColors.Lime );
        var scene = Scene.Create( "Desktop", new TransparentBackground( ) );
        var view = new Viewport( new( 100, 80 ) )
        {
            Zoom = zoom,
            Pan = new( pan, 0 ),
            SurfaceOffset = new( 1000, 0 ),
            Frozen = new( asset, true )
        };

        var bytes = DocumentRaster.Render( scene, Backdrop.Live, view, 100, 80, _ => png,
            _ => null, ComposerTests.Font( ), stop: TestContext.Current.CancellationToken );

        using var pixels = SKBitmap.Decode( bytes );

        Assert.Equal( new SKColor( red, green, 0 ), pixels.GetPixel( x, y ) );
    }
}
