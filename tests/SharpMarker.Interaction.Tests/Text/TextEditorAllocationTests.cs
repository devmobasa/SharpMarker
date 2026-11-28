using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TextEditorAllocationTests
{
    [Fact]
    public void SelectingTextDoesNotAllocateInProportionToTheSceneSize( )
    {
        var small = MotionBytes( 10, false );
        var large = MotionBytes( 10000, false );
        Assert.InRange( small, 0, 1_850_000 );
        Assert.InRange( large, 0, 1_850_000 );
        Assert.InRange( large, 0, small + 65536 );
    }

    [Fact]
    public void TypingAndHeldCaretFramesDoNotAllocateInProportionToTheSceneSize( )
    {
        var small = MotionBytes( 10, true );
        var large = MotionBytes( 10000, true );
        Assert.InRange( small, 0, 1_850_000 );
        Assert.InRange( large, 0, 1_850_000 );
        Assert.InRange( large, 0, small + 65536 );
    }

    private static long MotionBytes( int count, bool typing )
    {
        var session = Session.Create( );
        var shapes = Enumerable
            .Range( 0, count )
            .Select( index => ( Shape ) new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( index * 2, 300 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Rectangle ),
                Size = new( 1, 1 )
            } )
            .ToImmutableArray( );

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };

        var config = new AppConfig { Session = new( ) { MaxShapesPerPage = count + 1 } };

        var s = Scenario
            .Start( config, session: session )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "Select this line" );

        s.App.Build( );
        s
            .Press( 210, 185 )
            .Move( 220, 185 );

        Assert.Contains( s.App.Build( ), node => node.Payload is TextSelectionVisual { Rectangles.IsEmpty: false } );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < 100; index++ )
        {
            if ( typing )
            {
                s
                    .Text( "x" )
                    .Key( TestKeys.ArrowLeft, repeat: true )
                    .Key( TestKeys.Backspace, repeat: true );

                s.App.Build( );
            }
            else
            {
                s.Move( 210 + index % 10 * 10, 185 );
                s.App.Build( );
            }
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;
        TestContext.Current.TestOutputHelper!.WriteLine( $"{count} shapes, typing={typing}: {allocated} bytes for 100 input/frame steps" );

        return allocated;
    }
}
