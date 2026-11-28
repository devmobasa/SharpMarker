using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HandleMotionAllocationTests
{
    [Theory]
    [InlineData( false, "vertex:0" )]
    [InlineData( true, "bend" )]
    public void HandleDragsWithChangingChromeDoNotGrowWithTheScene( bool arrow, string handle )
    {
        Measure( 10 );
        var small = Measure( 10 );
        var large = Measure( 10_000 );
        Assert.True( large <= small + 65_536 && large < 1_500_000, $"100 handle motions: {small} / {large} bytes" );

        long Measure( int count )
        {
            var session = Session.Create( );
            Shape target = arrow
                ? new ArrowShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 300, 250 ), 0 ),
                    Style = session.Tools.StyleFor( Tool.Arrow ),
                    End = new( 150, 50 ),
                    ArrowStyle = ArrowStyle.Curved,
                    Bend = .25f
                }
                : new PolygonShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 300, 250 ), 0 ),
                    Style = session.Tools.StyleFor( Tool.Polygon ),
                    Generator = new( PolygonGeneratorKind.Freeform, 3 ),
                    Vertices = [new( 0, 0 ), new( 150, 0 ), new( 75, 100 )]
                };

            var shapes = Enumerable
                .Range( 1, count - 1 )
                .Select( index => ( Shape ) new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 2000 + index * 5, 2000 ), 0 ),
                    Style = session.Tools.StyleFor( Tool.Rectangle ),
                    Size = new( 2, 2 )
                } )
                .Prepend( target )
                .ToImmutableArray( );

            session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
            var s = Scenario
                .Start( session: session )
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectNextObject );

            Assert.Equal( target.Id, Assert.Single( s.App.State.Selection ) );
            var grip = Assert.Single( s
                    .App.Build( )
                    .Where( node => node.Key.Owner == "selection:" + handle ) ).Bounds.Center;

            s.Press( grip.X, grip.Y );
            for ( var index = 0; index < 8; index++ )
            {
                s.Move( grip.X + 20 + index % 2, grip.Y + 20 );
                s.App.Build( );
            }

            var before = GC.GetAllocatedBytesForCurrentThread( );
            for ( var index = 0; index < 100; index++ )
            {
                s.Move( grip.X + 20 + index % 2, grip.Y + 20 );
                s.App.Tell( "Handle " + index );
                s.App.Build( );
            }

            var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
            s.Release( );
            Assert.Equal( 1, s.UndoCount );

            return bytes;
        }
    }
}
