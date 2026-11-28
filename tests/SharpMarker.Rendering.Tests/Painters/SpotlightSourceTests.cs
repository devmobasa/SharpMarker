using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class SpotlightSourceTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PendingPixelsLeaveDrawingsUnmagnifiedWhenThereIsNoOwnedUnderlay( bool frozen )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, backgroundPending: _ => true );
        using var target = ComposerTests.Target( );
        var asset = new AssetId( new string( 'c', 64 ) );
        var backdrop = frozen ? Backdrop.Live : new( null, new ImageBackground( asset ) { Frame = new( 0, 0, 400, 300 ) } );
        var viewport = new Viewport( new( 400, 300 ) ) { Frozen = frozen ? new( asset, true ) : null };
        var frame = SpotlightPaintingTests.Frame( [ComposerTests.Box( 210, 125 )], 200, 2, backdrop: backdrop );
        composer.Render( target, frame, viewport );

        Assert.Equal( new SKColor( 200, 20, 80 ), target.GetPixel( 211, 150 ) );
        Assert.Equal( 0, target.GetPixel( 200, 150 ).Alpha );
    }

    [Fact]
    public void CachedViewMotionKeepsNewlyExposedBoardPixelsAvailableToTheMagnifier( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var frame = SpotlightPaintingTests.Frame( [], 5, 2 );
        var viewport = new Viewport( new( 400, 300 ) ).ZoomAt( 2, new( 200, 150 ) );
        composer.Render( target, frame, viewport, refreshHz: 1_000_000 );
        viewport = viewport.PanBy( new( 8, 0 ) );
        var pan = composer.Render( target, frame, viewport, transientView: true, refreshHz: 1_000_000 );

        Assert.False( pan.DocumentRepainted );
        Assert.Equal( new SKColor( 250, 250, 250 ), target.GetPixel( 5, 150 ) );
        viewport = viewport.ZoomAt( 0.9f, new( 200, 150 ) );
        composer.Render( target, frame, viewport, transientView: true, refreshHz: 1_000_000 );
        Assert.Equal( new SKColor( 250, 250, 250 ), target.GetPixel( 5, 150 ) );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 0.5f )]
    public void OversizedOpeningsStillMagnifyAndClipWithoutUnboundedBuffers( float feather )
    {
        using var pixels = new SKBitmap( 2200, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( SKColors.White );
        using var sourceBitmap = new SKBitmap( pixels.Info );
        sourceBitmap.Erase( SKColors.Red );
        using var source = SKImage.FromBitmap( sourceBitmap );
        using var magnifier = new SpotlightMagnifier( );
        var visual = new PresentationVisual( PresentationKind.Spotlight, new( 1100, 150 ), 1023, 0.6f ) { Magnification = 2, Feather = feather };
        magnifier.Paint( canvas, source, visual, 1, SKMatrix.Identity );

        Assert.Equal( SKColors.Red, pixels.GetPixel( 1100, 150 ) );
        Assert.Equal( SKColors.White, pixels.GetPixel( 50, 150 ) );
        Assert.Equal( 255, pixels.GetPixel( 90, 150 ).Alpha );
        Assert.Equal( feather == 0, pixels.GetPixel( 90, 150 ).Green == 0 );
    }

    [Theory]
    [InlineData( 2, 200 )]
    [InlineData( 4, 200.4f )]
    public void ThePointerStaysFixedAndOffsetsSampleTheReciprocalDistance( float factor, float pointer )
    {
        using var sourceBitmap = ComposerTests.Target( );
        for ( var y = 0; y < sourceBitmap.Height; y++ )
        {
            for ( var x = 0; x < sourceBitmap.Width; x++ )
            {
                sourceBitmap.SetPixel( x, y, new( ( byte ) (x % 256), ( byte ) (y % 256), 0 ) );
            }
        }

        using var source = SKImage.FromBitmap( sourceBitmap );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        using var magnifier = new SpotlightMagnifier( );
        var visual = new PresentationVisual( PresentationKind.Spotlight, new( pointer, 150 ), 80, 0.6f ) { Magnification = factor };
        magnifier.Paint( canvas, source, visual, 1, SKMatrix.Identity );

        Assert.InRange( target.GetPixel( 200, 150 ).Red, 199, 201 );
        Assert.InRange( target.GetPixel( 200, 150 ).Green, 149, 151 );
        var expectedX = 200 + 40 / factor;
        Assert.InRange( target.GetPixel( 240, 150 ).Red, expectedX - 1, expectedX + 1 );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PagePicturesAndFrozenDesktopsSupplyThePixelsUnderDrawings( bool frozen )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var png = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( x, _ ) => x < 210 ? SKColors.White : SKColors.Blue );
        using var composer = new FrameComposer( text, _ => png );
        using var target = ComposerTests.Target( );
        var asset = new AssetId( new string( 'a', 64 ) );
        var backdrop = frozen ? Backdrop.Live : new( null, new ImageBackground( asset ) { Frame = new( 0, 0, 400, 300 ) } );
        var view = new Viewport( new( 400, 300 ) ) { Frozen = frozen ? new( asset, true ) : null };
        var frame = SpotlightPaintingTests.Frame( [], 200, 2, backdrop: backdrop );
        composer.Render( target, frame, view );

        Assert.Equal( SKColors.White, target.GetPixel( 215, 150 ) );
        Assert.Equal( SKColors.Blue, target.GetPixel( 230, 150 ) );
    }
}
