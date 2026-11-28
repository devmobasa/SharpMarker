using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class MeasurePaintingTests
{
    [Fact]
    public void ASavedZoomedWindowKeepsItsWholeSizeVisibleAfterThePointerMoves( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null );
        using var pixels = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Scenario
            .Start( )
            .Move( 400, 300 )
            .Command( CommandNames.ZoomIn );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
            new FrozenCaptured( s.Scene.Id, new( new( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );

        s.App.SettleView( );
        s.Command( CommandNames.ToggleMeasure );
        s.App.ShowPickerWindows( Assert.Single( s.Effects.OfType<ListWindows>( ) )
            .Picker, [new( new( 0, 0, 800, 600 ), new( 1000, 750 ) )] );

        s
            .Press( 400, 300 )
            .Release( )
            .Move( 150, 150 );

        // Paint the ruler itself so text in the zoom pill cannot stand in for the missing size label.
        var frame = s
            .App.Build( )
            .Where( node => node.Payload is ScreenRegionVisual )
            .ToImmutableArray( );

        var ruler = Assert.IsType<ScreenRegionVisual>( Assert.Single( frame )
            .Payload );

        Assert.True( ruler.Region is { Right: > 800, Bottom: > 600 } );
        Assert.Equal( "1000 × 750", ruler.Size );
        composer.Render( pixels, frame, s.App.State.Viewport, 1, forceFull: true );

        // Inside the output's bottom-right corner, away from the outline and legend, the retained label must still have visible text.
        var ink = 0;
        for ( var y = 568; y < 590; y++ )
        {
            for ( var x = 650; x < 790; x++ )
            {
                var pixel = pixels.GetPixel( x, y );
                if ( pixel is { Red: > 200, Green: > 200, Blue: > 200 } )
                {
                    ink++;
                }
            }
        }

        Assert.True( ink > 20, $"The saved window size is not visible: {ink} text pixels at its visible corner" );
    }
}
