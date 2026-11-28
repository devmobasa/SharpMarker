using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class GestureTests
{
    [Fact]
    public void EveryWholePixelDragStepChangesPositionIncludingTheRailTurns( )
    {
        foreach ( var gesture in new[] { "toolbar", "width", "stroke", "spotlight", "pan" } )
        {
            var points = Enumerable
                .Range( 0, 420 )
                .Select( step => BaselineGestures.MotionPoint( gesture, step ) )
                .ToArray( );

            Assert.All( points.Zip( points.Skip( 1 ) ),
                pair => Assert.True( Math.Max( Math.Abs( pair.First.X - pair.Second.X ), Math.Abs( pair.First.Y - pair.Second.Y ) ) >= 1 ) );
        }
    }

    [Fact]
    public void PointerGeometryAndPreparationMatchTheIndependentPythonFixture( )
    {
        var fixture = JsonNode.Parse( File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "Fixtures", "gestures.json" ) ) )!.AsArray( );
        foreach ( var row in fixture )
        {
            var gesture = row!["gesture"]!.GetValue<string>( );
            var point = BaselineGestures.MotionPoint( gesture, row["step"]!.GetValue<int>( ) );
            Assert.Equal( row["x"]!.GetValue<int>( ), point.X );
            Assert.Equal( row["y"]!.GetValue<int>( ), point.Y );
            Assert.Equal( row["prepare"]!.GetValue<string>( ), BaselineGestures.Prepare( gesture ) );
        }

        Assert.Throws<ArgumentException>( ( ) => BaselineGestures.Prepare( "unknown" ) );
    }
}
