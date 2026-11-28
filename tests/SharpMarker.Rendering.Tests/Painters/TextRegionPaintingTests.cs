using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Copy text from screen dims everything but the region being chosen, and tints only the region while it is read.</summary>
public sealed class TextRegionPaintingTests
{
    [Fact]
    public void TheSelectorDimsAllButItsHoleAndTheScanTintsOnlyTheRegion( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null );
        using var pixels = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlShiftX );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
            new FrozenCaptured( s.Scene.Id, new( new( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );

        // The frozen desktop paints as an even grey placeholder here, so the overlays show against it.
        s
            .Press( 200, 200 )
            .Move( 400, 300 );

        composer.Render( pixels, s.App.Build( ), s.App.State.Viewport, 1, forceFull: true );

        Assert.True( pixels.GetPixel( 100, 250 )
                         .Red +
                     20 <
                     pixels.GetPixel( 300, 250 )
                         .Red );

        Assert.True( pixels.GetPixel( 200, 250 )
                         .Red >
                     pixels.GetPixel( 300, 250 )
                         .Red +
                     20 );

        s.Release( );
        s.Advance( 600 );
        composer.Render( pixels, s.App.Build( ), s.App.State.Viewport, 1, forceFull: true );

        var outside = pixels.GetPixel( 100, 250 );
        var inside = pixels.GetPixel( 300, 250 );
        Assert.Equal( (outside.Red, outside.Red), (outside.Green, outside.Blue) );
        Assert.True( inside.Blue > inside.Red + 10 );
    }
}
