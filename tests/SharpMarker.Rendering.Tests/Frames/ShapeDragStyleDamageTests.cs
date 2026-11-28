using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed class ShapeDragStyleDamageTests
{
    private const int OutputWidth = 1000;

    private const int OutputHeight = 700;

    private const int DamageAreaDivisor = 4;

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void RestylingWithoutMotionDamagesTheShapeLocallyAndMatchesAFullFrame( int scale )
    {
        var s = Scenario.StartCanvas( size: new( OutputWidth, OutputHeight ) ).Command( CommandNames.SetColorGreen );
        s.Press( 400, 300, Modifiers.Ctrl ).Move( 520, 380, Modifiers.Ctrl );
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight, scale );
        frames.Render( s );

        foreach ( var key in new[] { "Ctrl+R", "Ctrl+Shift++", "Ctrl+Shift+-" } )
        {
            s.Key( key );
            var damaged = frames.Render( s );
            Assert.Contains( frames.Regions, region => region.Contains( new Point2( 460 * scale, 340 * scale ) ) );
            Assert.True( damaged < OutputWidth * OutputHeight * scale * scale / DamageAreaDivisor, $"Restyling damaged {damaged} pixels." );
        }

        s.Key( TestKeys.Escape ).Release( );
        frames.Render( s );
        Assert.Empty( s.Scene.Shapes );
    }
}
