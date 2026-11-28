using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class RedactionAllocationTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DrawingAndDraggingRedactionsWithChangingChromeDoNotScaleWithSceneCount( bool move )
    {
        Measure( 10 );
        var small = Measure( 10 );
        var large = Measure( 10_000 );
        Assert.True( large <= small + 65_536 && large < 1_500_000, $"100 redaction motions: {small} / {large}" );

        long Measure( int count )
        {
            var session = Session.Create( );
            Shape target = new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 300, 250 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Redaction ),
                Area = new( RedactionAreaKind.Rectangle, new( 150, 100 ) ),
                Mode = RedactionMode.BlackOut
            };

            var shapes = Enumerable
                .Range( 1, count - 1 )
                .Select( index => ( Shape ) new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 2000 + index * 5, 2000 ), 0 ),
                    Style = session.Tools.StyleFor( Tool.Rectangle ),
                    Size = new( 30, 30 )
                } )
                .Prepend( target )
                .ToImmutableArray( );

            session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
            var s = Scenario.Start( new AppConfig { Session = new( ) { MaxShapesPerPage = count + 1 } }, session: session );
            if ( move )
            {
                s
                    .Command( CommandNames.EnterSelectMode )
                    .Command( CommandNames.SelectNextObject );

                s.Press( 350, 300 );
            }
            else
            {
                s
                    .Command( CommandNames.EnterRedactionMode )
                    .Command( CommandNames.RedactionBlackout )
                    .Press( 200, 200 );
            }

            for ( var index = 0; index < 8; index++ )
            {
                s.Move( 400 + index % 2, 350 );
                s.App.Build( );
            }

            var before = GC.GetAllocatedBytesForCurrentThread( );
            for ( var index = 0; index < 100; index++ )
            {
                s.Move( 400 + index % 2, 350 );
                s.App.Tell( "Redaction " + index );
                s.App.Build( );
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;
            s.Release( );
            Assert.Single( s.Session.Histories[s.Scene.Id].Undo );

            return allocated;
        }
    }
}
