using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeGestureAdmissionTests
{

    [Theory]
    [InlineData( CommandNames.EnterRectangleMode, 0.9f, 20f )]
    [InlineData( CommandNames.EnterEllipseMode, 20f, 0.9f )]
    [InlineData( CommandNames.EnterLineMode, 0.4f, 0.4f )]
    [InlineData( CommandNames.EnterArrowMode, 0.4f, 0.4f )]
    public void SubpixelShapesAreDiscardedWithoutHistory( string tool, float x, float y )
    {
        var s = Scenario
            .Start( )
            .Command( tool )
            .Press( 200, 200 )
            .Move( 200 + x, 200 + y )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }
}
