using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A callout keeps the chosen width, but a thick ring once covered its badge down to a speck; the ring is drawn at most a third of
/// the radius wide.
/// </summary>
public sealed class CalloutRingTests
{
    [Fact]
    public void AThickRingNeverCoversTheNumber( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario
            .Start( size: new( 600, 300 ) )
            .Command( CommandNames.ToggleBlackboard )
            .Command( CommandNames.SetColorRed )
            .Command( CommandNames.EnterCalloutMode )
            .Command( CommandNames.SetDrawingThickness, 30f );

        s
            .Press( 300, 200 )
            .Release( );

        var callout = Assert.IsType<CalloutShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 30, callout.Style.Width );
        var target = new SKBitmap( 600, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, s.App.Build( ), s.App.State.Viewport, 1 );

        // Between the number and the ring the badge shows its fill; a 30 px ring reached in to 3 px from the centre.
        Assert.Equal( new SKColor( 255, 64, 64 ), target.GetPixel( 300 + ( int ) (callout.Radius * 0.65f), 200 ) );
        Assert.NotEqual( target.GetPixel( 300 + ( int ) callout.Radius + 12, 200 ), target.GetPixel( 300 + ( int ) callout.Radius, 200 ) );
    }
}
