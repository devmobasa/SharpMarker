using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ObjectEraserPaintedEdgeTests
{

    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    public void EraserHitsPaintedEdgeOfThickStroke( float zoom )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { DefaultThickness = 16 } } )
            .Command( CommandNames.EnterHighlighterMode )
            .Press( 200, 250 )
            .Move( 350, 250 )
            .Release( );

        if ( zoom > 1 )
        {
            s.Command( CommandNames.ZoomIn );
        }

        s.Command( CommandNames.EnterObjectEraserMode );
        var point = s.App.State.Viewport.ToScreen( new Point2( 280, 265 ) );
        s
            .Press( point.X, point.Y )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
    }
}
